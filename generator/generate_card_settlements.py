#!/usr/bin/env python3
"""Build weekly pacs.008.001.08 (CBPR+) merchant settlements from the clean card-transaction seed.

One credit transfer per merchant, currency and week (Mon-Sun): net = approved DB + CP - RF.
Quarantined rows (card_ground_truth.csv) and PA/RV, RI, 3D, RG, CF and NOK rows do not settle.
Every settlement is written as a message; the checks set Status:
  ACCEPTED
  REJECTED R-BUS-01  net not above zero (refund wave); the amount also fails the XSD (R-SCH-01)
  REJECTED R-REF-01  creditor agent BIC not in bics_destination.csv (stale merchant bank details)
BICs are fictitious (ZZ prefix, ISO 9362 format).

Outputs: generator/reference/card_settlements/<MsgId>.xml, generator/reference/card_settlements.csv,
         sql/04_seed_card_settlements.sql

Usage: python3 generator/generate_card_settlements.py [--seed N] [--root PATH]
"""
from __future__ import annotations

import argparse
import csv
import hashlib
import random
import uuid
from dataclasses import dataclass
from datetime import date, datetime, timedelta
from decimal import Decimal
from pathlib import Path
from xml.sax.saxutils import escape

DEFAULT_SEED = 20261109
HEAD_NS = "urn:iso:std:iso:20022:tech:xsd:head.001.001.02"
DOC_NS = "urn:iso:std:iso:20022:tech:xsd:pacs.008.001.08"
CREATION_TIME = "06:00:00.000+00:00"
CATEGORY_PURPOSE = "SUPP"  # R-BUS-05
CHARGE_BEARER = "SHAR"  # CBPR+ XSD: DEBT, CRED, SHAR only
FIRST_WEEK = date(2026, 11, 2)
WEEKS = 4

# Creditor agent (merchant bank); dated overrides model changed bank details.
CREDITOR_BIC = {"Contoso Outdoor": "ZZDAUS22", "Fabrikam Books": "ZZDBIE22", "Northwind Coffee": "ZZDCGB22",
                "Tailspin Travel": "ZZDGUS22"}
CREDITOR_BIC_CHANGES = [("Fabrikam Books", date(2026, 11, 16), "ZZDZIE22")]  # not in the directory

IBAN_BRANCH = {"GB": "400000", "IE": "930000"}  # BBAN: bank code + branch + 8-digit account
TOWN = {"US": "SEATTLE", "IE": "DUBLIN", "GB": "LONDON"}
SETTLING = {"DB": 1, "CP": 1, "RF": -1}


@dataclass
class Settlement:
    merchant_id: str
    merchant_name: str
    currency: str
    acquirer_name: str
    country: str
    window: tuple[date, date]
    items: list[dict[str, str]]

    def total(self, payment_type: str) -> tuple[int, Decimal]:
        rows = [r for r in self.items if r["PaymentType"] == payment_type]
        amount_column = "Debit" if SETTLING[payment_type] < 0 else "Credit"
        return len(rows), sum((Decimal(r[amount_column]) for r in rows), Decimal("0.00"))

    @property
    def net(self) -> Decimal:
        return sum((SETTLING[t] * self.total(t)[1] for t in SETTLING), Decimal("0.00"))


def bics(path: Path) -> dict[str, str]:
    with path.open(newline="", encoding="utf-8") as handle:
        return {row["BIC"]: row["Country"] for row in csv.DictReader(handle)}


def first_bic_by_country(directory: dict[str, str]) -> dict[str, str]:
    result: dict[str, str] = {}
    for bic, country in directory.items():
        result.setdefault(country, bic)
    return result


def creditor_bic(merchant: str, week_start: date) -> str:
    bic = CREDITOR_BIC[merchant]
    for name, since, changed in CREDITOR_BIC_CHANGES:
        if name == merchant and week_start >= since:
            bic = changed
    return bic


def account_digits(*parts: str) -> str:
    """Eight stable digits from a hash, so accounts do not change between runs."""
    return f"{int(hashlib.sha256('|'.join(parts).encode()).hexdigest(), 16) % 10**8:08d}"


def iban(country: str, bank_code: str, account: str) -> str:
    bban = bank_code + IBAN_BRANCH[country] + account
    numeric = "".join(str(int(ch, 36)) for ch in bban + country + "00")
    value = f"{country}{98 - int(numeric) % 97:02d}{bban}"
    if not iban_is_valid(value):  # R-FMT-02
        raise ValueError(f"generated IBAN fails mod-97: {value}")
    return value


def iban_is_valid(value: str) -> bool:
    return int("".join(str(int(ch, 36)) for ch in value[4:] + value[:4])) % 97 == 1


def account_xml(country: str, bic: str, owner: str, currency: str, indent: str) -> str:
    digits = account_digits(bic, owner)
    if country in IBAN_BRANCH:
        identifier = f"<Doc:IBAN>{iban(country, bic[:4], digits)}</Doc:IBAN>"
    else:
        identifier = f"<Doc:Othr><Doc:Id>{digits}{account_digits(owner, bic)[:4]}</Doc:Id></Doc:Othr>"
    return (f"{indent}<Doc:Id>{identifier}</Doc:Id>\n"
            f"{indent}<Doc:Ccy>{currency}</Doc:Ccy>")


def next_business_day(day: date) -> date:
    day += timedelta(days=1)
    while day.weekday() >= 5:
        day += timedelta(days=1)
    return day


def clean_rows(reference: Path) -> list[dict[str, str]]:
    with (reference / "card_ground_truth.csv").open(newline="", encoding="utf-8") as handle:
        quarantined = {int(r["LineNumber"]) for r in csv.DictReader(handle, delimiter=";") if r["Kind"] == "DEFECT"}
    lines = (reference / "card_transactions_raw.csv").read_text(encoding="utf-8").splitlines()
    header = lines[0].split(";")
    return [dict(zip(header, line.split(";"))) for n, line in enumerate(lines[1:], start=2) if n not in quarantined]


def load_settlements(rows: list[dict[str, str]]) -> list[Settlement]:
    groups: dict[tuple[str, str, date], Settlement] = {}
    for row in rows:
        if row["Result"] != "ACK" or row["PaymentType"] not in SETTLING:
            continue
        day = datetime.strptime(row["RequestTimestamp"], "%Y-%m-%d %H:%M:%S").date()
        week = (day - FIRST_WEEK).days // 7
        if not 0 <= week < WEEKS:
            continue
        start = FIRST_WEEK + timedelta(weeks=week)
        key = (row["MerchantId"], row["Currency"], start)
        if key not in groups:
            groups[key] = Settlement(row["MerchantId"], row["MerchantName"], row["Currency"], row["ClearingInstituteName"],
                                     row["ClearingInstituteCountry"], (start, start + timedelta(days=6)), [])
        groups[key].items.append(row)
    return sorted(groups.values(), key=lambda s: (s.window[0], s.merchant_name, s.currency))


def build_message(s: Settlement, msg_id: str, end_to_end: str, uetr: str, created: str, settle: date,
                  debtor_bic: str, creditor_bic: str) -> str:
    sales, captures, refunds = (s.total(t) for t in ("DB", "CP", "RF"))
    remittance = (f"Card settlement {s.window[0]:%Y-%m-%d} to {s.window[1]:%Y-%m-%d}: "
                  f"{sales[0]} sales, {captures[0]} captures, {refunds[0]} refunds")
    acquirer, merchant = escape(s.acquirer_name.upper()), escape(s.merchant_name.upper())
    town = TOWN[s.country]
    i = "            "
    return f"""<?xml version="1.0" encoding="UTF-8" ?>
<RequestPayload>
<h:AppHdr xmlns:h="{HEAD_NS}">
    <h:Fr><h:FIId><h:FinInstnId><h:BICFI>{debtor_bic}</h:BICFI></h:FinInstnId></h:FIId></h:Fr>
    <h:To><h:FIId><h:FinInstnId><h:BICFI>{creditor_bic}</h:BICFI></h:FinInstnId></h:FIId></h:To>
    <h:BizMsgIdr>{msg_id}</h:BizMsgIdr>
    <h:MsgDefIdr>pacs.008.001.08</h:MsgDefIdr>
    <h:BizSvc>swift.cbprplus.01</h:BizSvc>
    <h:CreDt>{created}</h:CreDt>
</h:AppHdr>
<Doc:Document xmlns:Doc="{DOC_NS}">
    <Doc:FIToFICstmrCdtTrf>
        <Doc:GrpHdr>
            <Doc:MsgId>{msg_id}</Doc:MsgId>
            <Doc:CreDtTm>{created}</Doc:CreDtTm>
            <Doc:NbOfTxs>1</Doc:NbOfTxs>
            <Doc:SttlmInf>
                <Doc:SttlmMtd>INDA</Doc:SttlmMtd>
            </Doc:SttlmInf>
        </Doc:GrpHdr>
        <Doc:CdtTrfTxInf>
            <Doc:PmtId>
                <Doc:InstrId>{msg_id}</Doc:InstrId>
                <Doc:EndToEndId>{end_to_end}</Doc:EndToEndId>
                <Doc:UETR>{uetr}</Doc:UETR>
            </Doc:PmtId>
            <Doc:PmtTpInf>
                <Doc:CtgyPurp>
                    <Doc:Cd>{CATEGORY_PURPOSE}</Doc:Cd>
                </Doc:CtgyPurp>
            </Doc:PmtTpInf>
            <Doc:IntrBkSttlmAmt Ccy="{s.currency}">{s.net:.2f}</Doc:IntrBkSttlmAmt>
            <Doc:IntrBkSttlmDt>{settle:%Y-%m-%d}</Doc:IntrBkSttlmDt>
            <Doc:ChrgBr>{CHARGE_BEARER}</Doc:ChrgBr>
            <Doc:InstgAgt><Doc:FinInstnId><Doc:BICFI>{debtor_bic}</Doc:BICFI></Doc:FinInstnId></Doc:InstgAgt>
            <Doc:InstdAgt><Doc:FinInstnId><Doc:BICFI>{creditor_bic}</Doc:BICFI></Doc:FinInstnId></Doc:InstdAgt>
            <Doc:Dbtr>
                <Doc:Nm>{acquirer}</Doc:Nm>
                <Doc:PstlAdr><Doc:TwnNm>{town}</Doc:TwnNm><Doc:Ctry>{s.country}</Doc:Ctry></Doc:PstlAdr>
            </Doc:Dbtr>
            <Doc:DbtrAcct>
{account_xml(s.country, debtor_bic, s.acquirer_name, s.currency, i + "    ")}
            </Doc:DbtrAcct>
            <Doc:DbtrAgt><Doc:FinInstnId><Doc:BICFI>{debtor_bic}</Doc:BICFI></Doc:FinInstnId></Doc:DbtrAgt>
            <Doc:CdtrAgt><Doc:FinInstnId><Doc:BICFI>{creditor_bic}</Doc:BICFI></Doc:FinInstnId></Doc:CdtrAgt>
            <Doc:Cdtr>
                <Doc:Nm>{merchant}</Doc:Nm>
                <Doc:PstlAdr><Doc:TwnNm>{town}</Doc:TwnNm><Doc:Ctry>{s.country}</Doc:Ctry></Doc:PstlAdr>
            </Doc:Cdtr>
            <Doc:CdtrAcct>
{account_xml(s.country, creditor_bic, s.merchant_id, s.currency, i + "    ")}
            </Doc:CdtrAcct>
            <Doc:RmtInf>
                <Doc:Ustrd>{escape(remittance)}</Doc:Ustrd>
            </Doc:RmtInf>
        </Doc:CdtTrfTxInf>
    </Doc:FIToFICstmrCdtTrf>
</Doc:Document>
</RequestPayload>
"""


def sql_text(value: str) -> str:
    return "N'" + value.replace("'", "''") + "'" if value else "NULL"


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--seed", type=int, default=DEFAULT_SEED)
    parser.add_argument("--root", type=Path, default=Path(__file__).resolve().parent.parent, help="repository root")
    args = parser.parse_args()

    reference = args.root / "generator" / "reference"
    source_directory = bics(reference / "bics_source.csv")
    destination_directory = bics(reference / "bics_destination.csv")
    debtor_by_country = first_bic_by_country(source_directory)
    rng = random.Random(args.seed)

    out_dir = reference / "card_settlements"
    out_dir.mkdir(exist_ok=True)
    for stale in out_dir.glob("*.xml"):
        stale.unlink()

    summary: list[dict[str, str]] = []
    items_sql: list[str] = []
    numbers: dict[date, int] = {}
    for s in load_settlements(clean_rows(reference)):
        settle = next_business_day(s.window[1])
        numbers[settle] = numbers.get(settle, 0) + 1
        msg_id = f"ZZSTL{settle:%Y%m%d}{numbers[settle]:03d}"
        end_to_end = f"CARDSTL-{settle:%Y%m%d}-{s.merchant_id[:8].upper()}"
        uetr = str(uuid.UUID(int=rng.getrandbits(128), version=4))
        debtor, creditor = debtor_by_country[s.country], creditor_bic(s.merchant_name, s.window[0])
        failures = [code for code, failed in (("R-BUS-01", s.net <= 0), ("R-REF-01", creditor not in destination_directory)) if failed]
        created = f"{settle:%Y-%m-%d}T{CREATION_TIME}"
        file_name = f"{msg_id}.xml"
        (out_dir / file_name).write_text(build_message(s, msg_id, end_to_end, uetr, created, settle, debtor, creditor),
                                         encoding="utf-8")

        (sales_n, sales), (cap_n, cap), (ref_n, ref) = (s.total(t) for t in ("DB", "CP", "RF"))
        summary.append({
            "MsgId": msg_id, "EndToEndId": end_to_end, "UETR": uetr, "MerchantId": s.merchant_id,
            "MerchantName": s.merchant_name, "Currency": s.currency, "WindowStart": f"{s.window[0]}",
            "WindowEnd": f"{s.window[1]}", "SettlementDate": f"{settle}", "SalesCount": str(sales_n),
            "SalesAmount": f"{sales:.2f}", "CaptureCount": str(cap_n), "CaptureAmount": f"{cap:.2f}",
            "RefundCount": str(ref_n), "RefundAmount": f"{ref:.2f}", "NetAmount": f"{s.net:.2f}",
            "DebtorAgentBic": debtor, "CreditorAgentBic": creditor, "FileName": file_name,
            "Status": "REJECTED" if failures else "ACCEPTED", "FailureCodes": ",".join(failures),
        })
        items_sql += [f"({sql_text(msg_id)},{sql_text(item['UniqueId'])})" for item in s.items]

    numeric = {"SalesCount", "SalesAmount", "CaptureCount", "CaptureAmount", "RefundCount", "RefundAmount", "NetAmount"}
    columns = list(summary[0])
    sql = [
        "-- Weekly card merchant settlements (pacs.008), netting the clean rows of 03_seed_card_transactions.sql.",
        f"-- Generated by generator/generate_card_settlements.py (seed {args.seed}); do not edit by hand.",
        "USE Iso20022;",
        "SET NOCOUNT ON;",
        "GO",
        f"INSERT INTO dbo.CARD_SETTLEMENT ({','.join(columns)},CreationDateTime) VALUES",
        ",\n".join("(" + ",".join(r[k] if k in numeric else sql_text(r[k]) for k in columns)
                   + f",'{r['SettlementDate']}T06:00:00')" for r in summary) + ";",
        "GO",
    ]
    for i in range(0, len(items_sql), 500):  # SQL Server: at most 1,000 rows per VALUES list
        sql += ["INSERT INTO dbo.CARD_SETTLEMENT_ITEM (MsgId,UniqueId) VALUES", ",\n".join(items_sql[i:i + 500]) + ";", "GO"]
    with (reference / "card_settlements.csv").open("w", newline="", encoding="utf-8") as handle:
        writer = csv.DictWriter(handle, fieldnames=columns, delimiter=";", lineterminator="\n")
        writer.writeheader()
        writer.writerows(summary)
    (args.root / "sql" / "04_seed_card_settlements.sql").write_text("\n".join(sql) + "\n", encoding="utf-8")

    for r in summary:
        print(f"{r['MsgId']}  {r['MerchantName']:<17} {r['NetAmount']:>9} {r['Currency']}  "
              f"{r['DebtorAgentBic']} -> {r['CreditorAgentBic']}  {r['Status']} {r['FailureCodes']}")


if __name__ == "__main__":
    main()
