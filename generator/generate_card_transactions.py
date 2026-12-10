#!/usr/bin/env python3
"""Generate the card-transaction seed: a 28-day gateway export with injected defects and anomaly scenarios.

Sources:
  TabFormer extract  amount, MCC, brand, credit/debit (CC/DC), authorisation error, fraud flag (Altman, 2019; Apache-2.0)
  PaySim extract     order hour of day, simulation step mod 24 (Lopez-Rojas et al., 2016; CC BY-SA 4.0);
                     the day is uniform over the window (PaySim PAYMENT volume has multi-day gaps)
  Synthetic          gateway lifecycle, identifiers, result-code tuples, test BINs, RFC 5737/3849 IPs,
                     holder names, scenarios (outage, card testing, refund wave), injected defects

Outputs:
  generator/reference/card_transactions_raw.csv  export as delivered (semicolon; defects included)
  generator/reference/card_ground_truth.csv      DEFECT rows (expected guardrail) and SCENARIO rows (anomaly label)
  sql/03_seed_card_transactions.sql              clean rows, quarantine, scenario labels

Usage: python3 generator/generate_card_transactions.py [--seed N] [--root PATH]
"""
from __future__ import annotations

import argparse
import csv
import random
from dataclasses import dataclass, field
from datetime import datetime, timedelta
from pathlib import Path

DEFAULT_SEED = 20261102
START_DATE = datetime(2026, 11, 2)
DAYS = 28
ORDERS = 1720
PSP_NAME = "ZZPAYGATE"

COLUMNS = [
    "ShortId", "UniqueId", "PaymentType", "PaymentMethod", "Mode", "RequestTimestamp", "TransactionId",
    "ChannelName", "CustomerCountry", "AccountCountry", "AccountNumberLast4", "ReturnCode", "AccountHolder",
    "Brand", "Debit", "Credit", "Currency", "Result", "StatusCode", "ReasonCode", "Usage", "MerchantAccountId",
    "Bin", "Ip", "IpCountry", "BulkId", "Source", "ChannelId", "ReferenceId", "MerchantName", "PspName",
    "Descriptor", "MerchantAccountName", "ClearingInstituteName", "ClearingInstituteCountry",
    "ClearingInstituteType", "MerchantId", "ResultTimestamp", "CVVResult", "ECI",
]

# (ReturnCode, StatusCode, ReasonCode). 800.100.* = issuer (bank) decline; 100.* and 900.* = gateway side.
APPROVED = ("000.000.000", "90", "00")
THREEDS_OK = ("000.300.000", "00", "00")
THREEDS_FRICTIONLESS = ("000.400.110", "00", "00")
THREEDS_FAILED = ("100.390.124", "65", "85")
DECLINED_BY_ISSUER = ("800.100.152", "60", "95")
GATEWAY_TIMEOUT = ("900.100.300", "80", "30")
ERROR_CODES = {  # TabFormer "Errors?" -> decline tuple
    "Insufficient Balance": ("800.100.162", "60", "95"),
    "Bad Card Number": ("800.100.151", "60", "95"),
    "Bad Expiration": ("100.100.303", "70", "40"),
    "Technical Glitch": GATEWAY_TIMEOUT,
}

BINS = {"VISA": ["411111", "401288", "400000"], "MASTER": ["555555", "510510", "222300"]}
ECI = {"VISA": ("05", "06", "07"), "MASTER": ("02", "01", "00")}  # authenticated, attempted, none

GIVEN = ["Ana", "Ben", "Carla", "Daniel", "Elena", "Farid", "Grace", "Hiro", "Isabel", "James", "Kofi",
         "Laura", "Marco", "Nadia", "Oscar", "Priya", "Quinn", "Rosa", "Samuel", "Tara", "Victor", "Wen"]
FAMILY = ["Alvarez", "Brennan", "Castillo", "Dubois", "Eriksen", "Fischer", "Garcia", "Haddad", "Ito",
          "Kowalski", "Lindqvist", "Moreau", "Novak", "O'Connor", "Patel", "Reyes", "Santos", "Tanaka",
          "Walsh", "Yilmaz"]

MERCHANT_WEIGHTS = {"contoso": 0.30, "fabrikam": 0.25, "northwind": 0.25, "tailspin": 0.20}
FLOWS = [("purchase_3ds", 0.55), ("purchase", 0.20), ("preauth_cp", 0.10), ("preauth_rv", 0.05), ("registration", 0.10)]
KINDS = [("approved", 0.86), ("error", 0.11), ("fraud", 0.03)]
REFUND_RATE = 0.05

# Scenarios: (id, merchant, start, end); synthetic, labelled in the ground truth.
OUTAGE = ("S1-GATEWAY-OUTAGE", "northwind", datetime(2026, 11, 18, 10), datetime(2026, 11, 18, 14))
CARD_TESTING = ("S2-CARD-TESTING", "fabrikam", datetime(2026, 11, 24, 2), datetime(2026, 11, 24, 3, 30))
REFUND_WAVE = ("S3-REFUND-WAVE", "tailspin", datetime(2026, 11, 23), datetime(2026, 11, 30))
OUTAGE_ORDERS, OUTAGE_FAILURE_RATE = 45, 0.9
CARD_TESTING_ATTEMPTS = 70
REFUND_WAVE_SHARE = 0.55

# Guardrail checks, in evaluation order (src/Iso20022.Cards/CardGuardrails.cs).
DEFECTS = [  # (CheckId, count)
    ("R-CRD-01", 15),  # null amount on DB/PA
    ("R-CRD-02", 15),  # negative amount
    ("R-CRD-03", 10),  # Debit and Credit both set
    ("R-CRD-04", 15),  # amount without currency
    ("R-CRD-05", 15),  # Result not ACK/NOK or inconsistent with ReturnCode
    ("R-CRD-06", 20),  # duplicate delivery (same ShortId/UniqueId)
    ("R-CRD-07", 10),  # ReferenceId not in the export
    ("R-CRD-08", 10),  # ResultTimestamp before RequestTimestamp
    ("R-CRD-09", 10),  # malformed row (column count)
    ("R-CRD-10", 5),   # refund larger than the referenced sale
]
PARENT_QUARANTINED = "R-CRD-11"


@dataclass(frozen=True)
class Merchant:
    key: str
    name: str
    channel: str
    country: str
    currency: str
    merchant_id: str
    channel_id: str
    account_id: str
    foreign_countries: tuple[str, ...]

    @property
    def account_name(self) -> str:
        return f"ZZACQ-{self.currency}-{self.name.split()[0].upper()}-3DS"

    @property
    def clearing_name(self) -> str:
        return f"ZZ Demo Acquiring {self.country}"

    @property
    def clearing_type(self) -> str:
        return f"ZZACQ_{self.country}"


@dataclass
class Row:
    values: dict[str, str] = field(default_factory=dict)
    raw: str | None = None  # set for a malformed line

    def __getitem__(self, key: str) -> str:
        return self.values.get(key, "")

    def __setitem__(self, key: str, value: str) -> None:
        self.values[key] = value

    def line(self) -> str:
        return self.raw if self.raw is not None else ";".join(self[c] for c in COLUMNS)


def error_codes(errors: str) -> tuple[str, str, str]:
    return ERROR_CODES.get(errors, DECLINED_BY_ISSUER)


def parse(ts: str) -> datetime:
    return datetime.strptime(ts, "%Y-%m-%d %H:%M:%S")


def weighted(rng: random.Random, options: list[tuple[str, float]]) -> str:
    return rng.choices([o for o, _ in options], weights=[w for _, w in options])[0]


class Generator:
    def __init__(self, seed: int, sources: Path) -> None:
        self.rng = random.Random(seed)
        self.pools: dict[tuple[str, str], list[dict[str, str]]] = {}
        with (sources / "tabformer_online_extract.csv").open(newline="", encoding="utf-8") as fh:
            for r in csv.DictReader(fh):
                kind = "fraud" if r["IsFraud"] == "Yes" else "error" if r["Errors"] else "approved"
                self.pools.setdefault((r["Merchant"], kind), []).append(r)
        with (sources / "paysim_payment_extract.csv").open(newline="", encoding="utf-8") as fh:
            self.steps = [int(r["Step"]) for r in csv.DictReader(fh)]
        self.available = {k: list(v) for k, v in self.pools.items()}
        self.free_steps = list(self.steps)
        self.rows: list[Row] = []
        self.short_ids: set[str] = set()
        self.scenario: dict[str, str] = {}  # UniqueId -> scenario id
        self.merchants = {m.key: m for m in [
            Merchant("contoso", "Contoso Outdoor", "contoso-outdoor.com", "US", "USD", self.hex32(), self.hex32(), self.hex32(), ("CA", "MX", "GB")),
            Merchant("fabrikam", "Fabrikam Books", "fabrikambooks.ie", "IE", "EUR", self.hex32(), self.hex32(), self.hex32(), ("GB", "DE", "FR")),
            Merchant("northwind", "Northwind Coffee", "northwind.coffee", "GB", "GBP", self.hex32(), self.hex32(), self.hex32(), ("IE", "FR", "US")),
            Merchant("tailspin", "Tailspin Travel", "tailspintravel.com", "US", "USD", self.hex32(), self.hex32(), self.hex32(), ("CA", "GB", "TH")),
        ]}

    # identifiers
    def hex32(self) -> str:
        return "8a" + "".join(self.rng.choice("0123456789abcdef") for _ in range(30))

    def short_id(self) -> str:
        while True:
            value = ".".join(f"{self.rng.randrange(10_000):04d}" for _ in range(3))
            if value not in self.short_ids:
                self.short_ids.add(value)
                return value

    def order_id(self) -> str:
        return str(self.rng.randrange(100_000_000, 999_999_999))

    def ip(self) -> str:
        if self.rng.random() < 0.12:
            return f"2001:db8:{self.rng.randrange(0x10000):x}::{self.rng.randrange(1, 0xffff):x}"
        return f"{self.rng.choice(['192.0.2', '198.51.100', '203.0.113'])}.{self.rng.randrange(1, 255)}"

    # source draws: without replacement until a pool is exhausted, then refilled
    def draw(self, merchant: Merchant, kind: str) -> dict[str, str]:
        pool = self.available[(merchant.key, kind)]
        if not pool:
            pool.extend(self.pools[(merchant.key, kind)])
        return pool.pop(self.rng.randrange(len(pool)))

    def timestamp(self) -> datetime:
        if not self.free_steps:
            self.free_steps.extend(self.steps)
        hour = (self.free_steps.pop(self.rng.randrange(len(self.free_steps))) - 1) % 24
        return START_DATE + timedelta(days=self.rng.randrange(DAYS), hours=hour, minutes=self.rng.randrange(60),
                                      seconds=self.rng.randrange(60))

    def shopper(self, merchant: Merchant, card: dict[str, str]) -> dict[str, str]:
        country = merchant.country if self.rng.random() < 0.8 else self.rng.choice(merchant.foreign_countries)
        return {
            "CustomerCountry": country,
            "AccountCountry": country if self.rng.random() < 0.9 else self.rng.choice(merchant.foreign_countries),
            "AccountNumberLast4": f"{self.rng.randrange(10_000):04d}",
            "AccountHolder": f"{self.rng.choice(GIVEN)} {self.rng.choice(FAMILY)}",
            "Brand": card["Brand"],
            "Bin": self.rng.choice(BINS[card["Brand"]]),
            "Ip": self.ip(),
            "IpCountry": country,
        }

    # gateway operations
    def add(self, merchant: Merchant, shopper: dict[str, str], payment_type: str, method: str, codes: tuple[str, str, str],
            requested: datetime, latency_s: int, *, transaction_id: str, source: str, amount: float | None = None,
            amount_column: str = "Credit", reference: Row | None = None, eci: str = "", cvv: str = "",
            descriptor: bool = False, with_currency: bool = True) -> Row:
        return_code, status, reason = codes
        row = Row(dict(shopper))
        row.values.update({
            "ShortId": self.short_id(),
            "UniqueId": self.hex32(),
            "PaymentType": payment_type,
            "PaymentMethod": method,
            "Mode": "LIVE",
            "RequestTimestamp": f"{requested:%Y-%m-%d %H:%M:%S}",
            "ResultTimestamp": f"{requested + timedelta(seconds=latency_s):%Y-%m-%d %H:%M:%S}",
            "TransactionId": transaction_id,
            "ChannelName": merchant.channel,
            "ReturnCode": return_code,
            "Result": "ACK" if return_code.startswith("000.") else "NOK",
            "StatusCode": status,
            "ReasonCode": reason,
            "Usage": f"Order {transaction_id}" if payment_type in {"DB", "PA", "CP", "RF", "RV"} else "",
            "MerchantAccountId": merchant.account_id,
            "BulkId": f"{requested:%Y-%m-%d}",
            "Source": source,
            "ChannelId": merchant.channel_id,
            "ReferenceId": reference["UniqueId"] if reference else "",
            "MerchantName": merchant.name,
            "PspName": PSP_NAME,
            "MerchantAccountName": "" if payment_type in {"RI", "3D"} else merchant.account_name,
            "ClearingInstituteName": merchant.clearing_name,
            "ClearingInstituteCountry": merchant.country,
            "ClearingInstituteType": merchant.clearing_type,
            "MerchantId": merchant.merchant_id,
            "CVVResult": cvv,
            "ECI": eci,
        })
        if amount is not None:
            row[amount_column] = f"{amount:.2f}"
            if with_currency:
                row["Currency"] = merchant.currency
        if descriptor:
            row["Descriptor"] = f"{row['ShortId']} {merchant.channel} {transaction_id}"
        self.rows.append(row)
        return row

    def purchase(self, merchant: Merchant, *, three_ds: bool, kind: str, when: datetime | None = None,
                 outcome: tuple[str, str, str] | None = None) -> Row:
        """RI [+ 3D] + DB; kind is approved, error (decline from the TabFormer error) or fraud (3-D Secure failure)."""
        card = self.draw(merchant, kind)
        shopper, t, order = self.shopper(merchant, card), when or self.timestamp(), self.order_id()
        brand = card["Brand"]
        outcome = outcome or {"approved": APPROVED, "fraud": THREEDS_FAILED}.get(kind) or error_codes(card["Errors"])
        risk = self.add(merchant, shopper, "RI", "RM", APPROVED, t, 0, transaction_id=order, source="SYSTEM")
        secure = None
        if three_ds:
            codes = THREEDS_FAILED if kind == "fraud" else THREEDS_FRICTIONLESS if self.rng.random() < 0.3 else THREEDS_OK
            secure = self.add(merchant, shopper, "3D", "RM", codes, t + timedelta(seconds=2), self.rng.randrange(8, 75),
                              transaction_id=order, source="SYSTEM", eci="" if kind == "fraud" else ECI[brand][0])
        debit_eci = ("" if kind == "fraud" else ECI[brand][0]) if three_ds else ECI[brand][2]
        debit = self.add(merchant, shopper, "DB", card["CardType"], outcome, t + timedelta(seconds=self.rng.randrange(20, 90)),
                         self.rng.randrange(1, 30), transaction_id=order, source=self.rng.choice(["OPPUI", "OPPUI", "OPP"]),
                         amount=float(card["Amount"]), eci=debit_eci, cvv="" if three_ds else "M",
                         descriptor=outcome == APPROVED)
        for step in (risk, secure):
            if step is not None:
                step["ReferenceId"] = debit["UniqueId"]
        return debit

    def preauth(self, merchant: Merchant, *, follow_up: str, declined: bool) -> None:
        """RI [+ 3D] + PA, then CP (capture) or RV (reversal of a 1.00 card check)."""
        card = self.draw(merchant, "error" if declined else "approved")
        shopper, t, order = self.shopper(merchant, card), self.timestamp(), self.order_id()
        brand, method = card["Brand"], card["CardType"]
        risk = self.add(merchant, shopper, "RI", "RM", APPROVED, t, 0, transaction_id=order, source="SYSTEM")
        secure = None
        if follow_up == "CP":
            secure = self.add(merchant, shopper, "3D", "RM", THREEDS_OK, t + timedelta(seconds=2), self.rng.randrange(8, 60),
                              transaction_id=order, source="SYSTEM", eci=ECI[brand][0])
        amount = 1.00 if follow_up == "RV" and not declined else float(card["Amount"])
        pa = self.add(merchant, shopper, "PA", method, error_codes(card["Errors"]) if declined else APPROVED,
                      t + timedelta(seconds=self.rng.randrange(20, 80)), self.rng.randrange(2, 40), transaction_id=order,
                      source="OPPUI", amount=amount, eci=ECI[brand][0] if secure else ECI[brand][2],
                      cvv="" if secure else ("N" if declined else "M"), descriptor=not declined)
        for step in (risk, secure):
            if step is not None:
                step["ReferenceId"] = pa["UniqueId"]
        if declined:
            return
        later = parse(pa["RequestTimestamp"])
        if follow_up == "CP":
            captured = amount if self.rng.random() < 0.7 else round(amount * 0.8, 2)
            self.add(merchant, shopper, "CP", method, APPROVED, later + timedelta(days=1, hours=self.rng.randrange(1, 20)), 0,
                     transaction_id=order, source=self.rng.choice(["OPP", "BIP"]), amount=captured, reference=pa, descriptor=True)
        else:
            self.add(merchant, shopper, "RV", method, APPROVED, later + timedelta(minutes=self.rng.randrange(1, 30)), 0,
                     transaction_id=order, source="OPP", amount=amount, amount_column="Debit", reference=pa)

    def refund(self, merchant: Merchant, debit: Row, when: datetime) -> Row:
        shopper = {k: debit[k] for k in ("CustomerCountry", "AccountCountry", "AccountNumberLast4", "AccountHolder",
                                          "Brand", "Bin", "Ip", "IpCountry")}
        return self.add(merchant, shopper, "RF", debit["PaymentMethod"], APPROVED, when, 2, transaction_id=debit["TransactionId"],
                        source="OPP", amount=float(debit["Credit"]), amount_column="Debit", reference=debit)

    def registration(self, merchant: Merchant, *, declined: bool) -> None:
        """RG stores the card (zero amount); CF confirms it."""
        card = self.draw(merchant, "error" if declined else "approved")
        shopper, t, order = self.shopper(merchant, card), self.timestamp(), self.order_id()
        rg = self.add(merchant, shopper, "RG", card["CardType"], error_codes(card["Errors"]) if declined else APPROVED, t,
                      self.rng.randrange(2, 30), transaction_id=order, source="OPPUI", amount=0.0, with_currency=False)
        if not declined:
            self.add(merchant, shopper, "CF", card["CardType"], APPROVED, t + timedelta(seconds=40), 0, transaction_id=order,
                     source="SYSTEM", amount=0.0, reference=rg, with_currency=False)

    # volume and scenarios
    def baseline(self) -> None:
        end = START_DATE + timedelta(days=DAYS)
        keys, weights = list(MERCHANT_WEIGHTS), list(MERCHANT_WEIGHTS.values())
        for _ in range(ORDERS):
            merchant = self.merchants[self.rng.choices(keys, weights=weights)[0]]
            flow, kind = weighted(self.rng, FLOWS), weighted(self.rng, KINDS)
            if flow.startswith("purchase"):
                debit = self.purchase(merchant, three_ds=flow == "purchase_3ds" or kind == "fraud", kind=kind)
                when = parse(debit["RequestTimestamp"]) + timedelta(days=self.rng.randrange(1, 7), hours=self.rng.randrange(24))
                if debit["Result"] == "ACK" and self.rng.random() < REFUND_RATE and when < end:
                    self.refund(merchant, debit, when)
            elif flow.startswith("preauth"):
                self.preauth(merchant, follow_up=flow[-2:].upper(), declined=kind != "approved")
            else:
                self.registration(merchant, declined=kind != "approved")

    def label(self, row: Row, scenario: str) -> None:
        self.scenario[row["UniqueId"]] = scenario

    def outage(self) -> None:
        """Acquirer connection lost: most debits time out at the gateway (900.100.300)."""
        scenario, key, start, end = OUTAGE
        merchant, span = self.merchants[key], int((end - start).total_seconds())
        for _ in range(OUTAGE_ORDERS):
            fails = self.rng.random() < OUTAGE_FAILURE_RATE
            debit = self.purchase(merchant, three_ds=True, kind="approved", when=start + timedelta(seconds=self.rng.randrange(span)),
                                  outcome=GATEWAY_TIMEOUT if fails else APPROVED)
            self.label(debit, scenario)

    def card_testing(self) -> None:
        """Enumeration attack: small API debits from one BIN and an unusual country, mostly declined by the issuer."""
        scenario, key, start, end = CARD_TESTING
        merchant, span = self.merchants[key], int((end - start).total_seconds())
        for _ in range(CARD_TESTING_ATTEMPTS):
            t, order = start + timedelta(seconds=self.rng.randrange(span)), self.order_id()
            shopper = {"CustomerCountry": "BR", "AccountCountry": "BR", "AccountNumberLast4": f"{self.rng.randrange(10_000):04d}",
                       "AccountHolder": f"{self.rng.choice(GIVEN)} {self.rng.choice(FAMILY)}", "Brand": "MASTER",
                       "Bin": "222300", "Ip": f"198.51.100.{self.rng.randrange(200, 255)}", "IpCountry": "BR"}
            roll = self.rng.random()
            codes = ERROR_CODES["Bad Card Number"] if roll < 0.7 else DECLINED_BY_ISSUER if roll < 0.9 else APPROVED
            risk = self.add(merchant, shopper, "RI", "RM", APPROVED, t, 0, transaction_id=order, source="SYSTEM")
            debit = self.add(merchant, shopper, "DB", "DC", codes, t + timedelta(seconds=self.rng.randrange(2, 8)), 1,
                             transaction_id=order, source="OPP", amount=round(self.rng.uniform(1.0, 4.99), 2),
                             eci=ECI["MASTER"][2], cvv="N" if codes != APPROVED else "M", descriptor=codes == APPROVED)
            risk["ReferenceId"] = debit["UniqueId"]
            self.label(debit, scenario)

    def refund_wave(self) -> None:
        """Cancellations: refunds in the last week for sales from earlier weeks; the weekly net turns negative."""
        scenario, key, start, end = REFUND_WAVE
        merchant, span = self.merchants[key], int((end - start).total_seconds())
        refunded = {r["ReferenceId"] for r in self.rows if r["PaymentType"] == "RF"}
        sales = [r for r in self.rows if r["MerchantName"] == merchant.name and r["PaymentType"] == "DB" and r["Result"] == "ACK"
                 and parse(r["RequestTimestamp"]) < start and r["UniqueId"] not in refunded and r["UniqueId"] not in self.scenario]
        for debit in self.rng.sample(sales, round(len(sales) * REFUND_WAVE_SHARE)):
            self.label(self.refund(merchant, debit, start + timedelta(seconds=self.rng.randrange(span))), scenario)

    def build(self) -> list[Row]:
        self.baseline()
        self.outage()
        self.card_testing()
        self.refund_wave()
        self.rows.sort(key=lambda r: (r["RequestTimestamp"], r["ShortId"]))
        return self.rows


@dataclass
class Defect:
    row: Row
    check: str
    detail: str


def inject_defects(rows: list[Row], rng: random.Random, protected: set[str]) -> tuple[list[Row], list[Defect]]:
    """One defect per targeted row; whole orders are reserved so defects never overlap or touch scenarios."""
    by_id = {r["UniqueId"]: r for r in rows}
    taken = {r["TransactionId"] for r in rows if r["UniqueId"] in protected}
    taken |= {by_id[u]["TransactionId"] for u in {r["ReferenceId"] for r in rows if r["UniqueId"] in protected} if u in by_id}
    defects: list[Defect] = []
    duplicates: list[tuple[Row, Row]] = []

    def pick(types: set[str]) -> Row:
        row = rng.choice([r for r in rows if r["PaymentType"] in types and r["TransactionId"] not in taken])
        taken.add(row["TransactionId"])
        return row

    for check, count in DEFECTS:
        for _ in range(count):
            if check == "R-CRD-01":
                row = pick({"DB", "PA"})
                row["Credit"] = ""
                detail = "DB/PA without amount"
            elif check == "R-CRD-02":
                row = pick({"DB", "PA"})
                row["Credit"] = f"-{row['Credit']}"
                detail = f"negative amount {row['Credit']}"
            elif check == "R-CRD-03":
                row = pick({"DB", "PA"})
                row["Debit"] = row["Credit"]
                detail = "Debit and Credit both set"
            elif check == "R-CRD-04":
                row = pick({"DB", "PA"})
                row["Currency"] = ""
                detail = "amount without currency"
            elif check == "R-CRD-05":
                row = pick({"DB"})
                row["Result"] = "NCK" if rng.random() < 0.5 else ("NOK" if row["Result"] == "ACK" else "ACK")
                detail = f"Result {row['Result']} with ReturnCode {row['ReturnCode']}"
            elif check == "R-CRD-06":
                original = pick({"RI", "3D", "DB", "PA", "CP", "RF", "RV", "RG", "CF"})
                row = Row(dict(original.values))
                duplicates.append((original, row))
                detail = f"ShortId {row['ShortId']} delivered twice"
            elif check == "R-CRD-07":
                row = pick({"CP", "RV"})
                row["ReferenceId"] = "8a" + "".join(rng.choice("0123456789abcdef") for _ in range(30))
                detail = "ReferenceId not in the export"
            elif check == "R-CRD-08":
                row = pick({"DB"})
                row["ResultTimestamp"] = f"{parse(row['RequestTimestamp']) - timedelta(seconds=rng.randrange(60, 3600)):%Y-%m-%d %H:%M:%S}"
                detail = "ResultTimestamp before RequestTimestamp"
            elif check == "R-CRD-09":
                row = pick({"RI"})
                row.raw = row.line().replace(";SYSTEM;", ";SYSTEM;;", 1)
                detail = f"{len(COLUMNS) + 1} fields, expected {len(COLUMNS)}"
            else:  # R-CRD-10
                row = pick({"RF"})
                row["Debit"] = f"{float(row['Debit']) * 2 + 10:.2f}"
                detail = "refund larger than the referenced sale"
            defects.append(Defect(row, check, detail))

    for original, duplicate in duplicates:
        rows.insert(rows.index(original) + 1, duplicate)
    return rows, defects


def cascade(rows: list[Row], defects: list[Defect]) -> list[Defect]:
    """Rows that reference a quarantined row are quarantined as well (R-CRD-11)."""
    quarantined = {id(d.row) for d in defects}
    removed = {d.row["UniqueId"] for d in defects if d.check != "R-CRD-06"}
    added: list[Defect] = []
    changed = True
    while changed:
        changed = False
        for row in rows:
            if id(row) not in quarantined and row["ReferenceId"] in removed:
                quarantined.add(id(row))
                removed.add(row["UniqueId"])
                added.append(Defect(row, PARENT_QUARANTINED, "references a quarantined row"))
                changed = True
    return defects + added


def sql_value(column: str, value: str) -> str:
    if value == "":
        return "NULL"
    if column in {"Debit", "Credit"}:
        return value
    return "N'" + value.replace("'", "''") + "'"


def sql_text(value: str) -> str:
    return "N'" + value.replace("'", "''") + "'"


def write_outputs(root: Path, rows: list[Row], defects: list[Defect], scenario: dict[str, str], seed: int) -> None:
    reference = root / "generator" / "reference"
    line_of = {id(r): n for n, r in enumerate(rows, start=2)}
    (reference / "card_transactions_raw.csv").write_text(
        ";".join(COLUMNS) + "\n" + "".join(r.line() + "\n" for r in rows), encoding="utf-8")

    quarantined = {id(d.row) for d in defects}
    clean = [r for r in rows if id(r) not in quarantined]
    clean_ids = {r["UniqueId"] for r in clean}
    labels = sorted((u, s) for u, s in scenario.items() if u in clean_ids)
    truth = sorted([(line_of[id(d.row)], d.row["UniqueId"], "DEFECT", d.check, d.detail) for d in defects] +
                   [(line_of[id(r)], r["UniqueId"], "SCENARIO", scenario[r["UniqueId"]], r["PaymentType"])
                    for r in clean if r["UniqueId"] in scenario])
    with (reference / "card_ground_truth.csv").open("w", newline="", encoding="utf-8") as fh:
        writer = csv.writer(fh, delimiter=";", lineterminator="\n")
        writer.writerow(["LineNumber", "UniqueId", "Kind", "Code", "Detail"])
        writer.writerows(truth)

    ordered = [r for r in clean if not r["ReferenceId"]] + [r for r in clean if r["ReferenceId"]]  # FK order
    columns = ",".join(COLUMNS)
    sql = [
        f"-- Card-transaction seed: {len(clean):,} clean rows, {len(defects)} quarantined, {len(labels)} scenario labels.",
        f"-- Generated by generator/generate_card_transactions.py (seed {seed}); do not edit by hand.",
        "USE Iso20022;",
        "SET NOCOUNT ON;",
        "GO",
    ]
    for i in range(0, len(ordered), 500):
        sql.append(f"INSERT INTO dbo.CARD_TRANSACTION ({columns}) VALUES")
        sql.append(",\n".join(f"({','.join(sql_value(c, r[c]) for c in COLUMNS)})" for r in ordered[i:i + 500]) + ";")
        sql.append("GO")
    sql.append("INSERT INTO dbo.CARD_TRANSACTION_QUARANTINE (LineNumber,UniqueId,CheckId,Detail,RawLine) VALUES")
    sql.append(",\n".join(f"({line_of[id(d.row)]},{sql_text(d.row['UniqueId'])},{sql_text(d.check)},{sql_text(d.detail)},"
                          f"{sql_text(d.row.line())})" for d in sorted(defects, key=lambda d: line_of[id(d.row)])) + ";")
    sql.append("INSERT INTO dbo.CARD_SCENARIO_LABEL (UniqueId,ScenarioId) VALUES")
    sql.append(",\n".join(f"({sql_text(u)},{sql_text(s)})" for u, s in labels) + ";")
    sql.append("GO")
    (root / "sql" / "03_seed_card_transactions.sql").write_text("\n".join(sql) + "\n", encoding="utf-8")


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--seed", type=int, default=DEFAULT_SEED)
    parser.add_argument("--root", type=Path, default=Path(__file__).resolve().parent.parent)
    args = parser.parse_args()

    generator = Generator(args.seed, args.root / "generator" / "reference" / "sources")
    rows = generator.build()
    rows, defects = inject_defects(rows, random.Random(args.seed + 1), set(generator.scenario))
    defects = cascade(rows, defects)
    write_outputs(args.root, rows, defects, generator.scenario, args.seed)

    def tally(values: list[str]) -> dict[str, int]:
        return {k: values.count(k) for k in sorted(set(values))}

    print(f"{len(rows)} rows; {sum(r['Result'] == 'NOK' for r in rows)} NOK; by type {tally([r['PaymentType'] for r in rows])}")
    print(f"quarantined {len(defects)}: {tally([d.check for d in defects])}")
    print(f"scenario rows: {tally(list(generator.scenario.values()))}")


if __name__ == "__main__":
    main()
