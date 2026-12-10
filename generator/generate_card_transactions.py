#!/usr/bin/env python3
"""Generate the 50-row card-transaction seed in the merchant transaction export layout.

Sources:
  TabFormer extract  amount, MCC, brand, credit/debit (CC/DC), authorisation error, fraud flag
  PaySim extract     order timestamp (simulation step = hour)
  Synthetic          gateway lifecycle, identifiers, result-code tuples, test BINs, RFC 5737/3849 IPs, holder names

Outputs: generator/reference/card_transactions_sample.csv, sql/03_seed_card_transactions.sql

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
PSP_NAME = "ZZPAYGATE"

COLUMNS = [
    "ShortId", "UniqueId", "PaymentType", "PaymentMethod", "Mode", "RequestTimestamp", "TransactionId",
    "ChannelName", "CustomerCountry", "AccountCountry", "AccountNumberLast4", "ReturnCode", "AccountHolder",
    "Brand", "Debit", "Credit", "Currency", "Result", "StatusCode", "ReasonCode", "Usage", "MerchantAccountId",
    "Bin", "Ip", "IpCountry", "BulkId", "Source", "ChannelId", "ReferenceId", "MerchantName", "PspName",
    "Descriptor", "MerchantAccountName", "ClearingInstituteName", "ClearingInstituteCountry",
    "ClearingInstituteType", "MerchantId", "ResultTimestamp", "CVVResult", "ECI",
]

# (ReturnCode, StatusCode, ReasonCode)
APPROVED = ("000.000.000", "90", "00")
THREEDS_OK = ("000.300.000", "00", "00")
THREEDS_FRICTIONLESS = ("000.400.110", "00", "00")
THREEDS_FAILED = ("100.390.124", "65", "85")
DECLINED_BY_ISSUER = ("800.100.152", "60", "95")
ERROR_CODES = {  # TabFormer "Errors?" -> decline tuple
    "Insufficient Balance": ("800.100.162", "60", "95"),
    "Bad Card Number": ("800.100.151", "60", "95"),
    "Bad Expiration": ("100.100.303", "70", "40"),
}

BINS = {"VISA": ["411111", "401288", "400000"], "MASTER": ["555555", "510510", "222300"]}
ECI = {"VISA": ("05", "06", "07"), "MASTER": ("02", "01", "00")}  # authenticated, attempted, none

GIVEN = ["Ana", "Ben", "Carla", "Daniel", "Elena", "Farid", "Grace", "Hiro", "Isabel", "James", "Kofi",
         "Laura", "Marco", "Nadia", "Oscar", "Priya", "Quinn", "Rosa", "Samuel", "Tara", "Victor", "Wen"]
FAMILY = ["Alvarez", "Brennan", "Castillo", "Dubois", "Eriksen", "Fischer", "Garcia", "Haddad", "Ito",
          "Kowalski", "Lindqvist", "Moreau", "Novak", "O'Connor", "Patel", "Reyes", "Santos", "Tanaka",
          "Walsh", "Yilmaz"]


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

    def __getitem__(self, key: str) -> str:
        return self.values.get(key, "")

    def __setitem__(self, key: str, value: str) -> None:
        self.values[key] = value


def error_codes(errors: str) -> tuple[str, str, str]:
    return ERROR_CODES.get(errors, DECLINED_BY_ISSUER)


def load_sources(folder: Path) -> tuple[dict[tuple[str, str], list[dict[str, str]]], list[dict[str, str]]]:
    pools: dict[tuple[str, str], list[dict[str, str]]] = {}
    with (folder / "tabformer_online_extract.csv").open(newline="", encoding="utf-8") as fh:
        for r in csv.DictReader(fh):
            kind = "fraud" if r["IsFraud"] == "Yes" else "error" if r["Errors"] else "approved"
            pools.setdefault((r["Merchant"], kind), []).append(r)
    with (folder / "paysim_payment_extract.csv").open(newline="", encoding="utf-8") as fh:
        steps = list(csv.DictReader(fh))
    return pools, steps


class Generator:
    def __init__(self, seed: int, sources: Path) -> None:
        self.rng = random.Random(seed)
        self.pools, self.steps = load_sources(sources)
        self.rows: list[Row] = []
        self.short_ids: set[str] = set()
        self.decline_codes: set[tuple[str, str, str]] = set()
        self.merchants = [
            Merchant("contoso", "Contoso Outdoor", "contoso-outdoor.com", "US", "USD", self.hex32(), self.hex32(), self.hex32(), ("CA", "MX", "GB")),
            Merchant("fabrikam", "Fabrikam Books", "fabrikambooks.ie", "IE", "EUR", self.hex32(), self.hex32(), self.hex32(), ("GB", "DE", "FR")),
            Merchant("northwind", "Northwind Coffee", "northwind.coffee", "GB", "GBP", self.hex32(), self.hex32(), self.hex32(), ("IE", "FR", "US")),
            Merchant("tailspin", "Tailspin Travel", "tailspintravel.com", "US", "USD", self.hex32(), self.hex32(), self.hex32(), ("CA", "GB", "TH")),
        ]

    def hex32(self) -> str:
        return "8a" + "".join(self.rng.choice("0123456789abcdef") for _ in range(30))

    def short_id(self) -> str:
        while True:
            value = ".".join(f"{self.rng.randrange(10_000):04d}" for _ in range(3))
            if value not in self.short_ids:
                self.short_ids.add(value)
                return value

    def ip(self) -> str:
        if self.rng.random() < 0.12:
            return f"2001:db8:{self.rng.randrange(0x10000):x}::{self.rng.randrange(1, 0xffff):x}"
        return f"{self.rng.choice(['192.0.2', '198.51.100', '203.0.113'])}.{self.rng.randrange(1, 255)}"

    def draw(self, merchant: Merchant, kind: str) -> dict[str, str]:
        pool = self.pools[(merchant.key, kind)]
        if kind == "error":  # stratify declines across error types
            unused = [i for i, r in enumerate(pool) if error_codes(r["Errors"]) not in self.decline_codes]
            index = self.rng.choice(unused) if unused else self.rng.randrange(len(pool))
            self.decline_codes.add(error_codes(pool[index]["Errors"]))
            return pool.pop(index)
        return pool.pop(self.rng.randrange(len(pool)))

    def timestamp(self) -> datetime:
        step = int(self.steps.pop(self.rng.randrange(len(self.steps)))["Step"]) - 1
        return START_DATE + timedelta(hours=step, minutes=self.rng.randrange(60), seconds=self.rng.randrange(60))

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

    def order_id(self) -> str:
        return str(self.rng.randrange(100_000_000, 999_999_999))

    def purchase(self, merchant: Merchant, *, three_ds: bool, kind: str, frictionless: bool = False) -> Row:
        """RI [+ 3D] + DB; kind is approved, error (issuer decline) or fraud (3-D Secure failure)."""
        card = self.draw(merchant, kind)
        shopper, t, order = self.shopper(merchant, card), self.timestamp(), self.order_id()
        brand = card["Brand"]
        outcome = {"approved": APPROVED, "fraud": THREEDS_FAILED}.get(kind) or error_codes(card["Errors"])
        risk = self.add(merchant, shopper, "RI", "RM", APPROVED, t, 0, transaction_id=order, source="SYSTEM")
        secure = None
        if three_ds:
            codes = THREEDS_FAILED if kind == "fraud" else THREEDS_FRICTIONLESS if frictionless else THREEDS_OK
            secure = self.add(merchant, shopper, "3D", "RM", codes, t + timedelta(seconds=2), self.rng.randrange(8, 75),
                              transaction_id=order, source="SYSTEM", eci="" if kind == "fraud" else ECI[brand][0])
        debit_eci = ("" if kind == "fraud" else ECI[brand][0]) if three_ds else ECI[brand][2]
        debit = self.add(merchant, shopper, "DB", card["CardType"], outcome, t + timedelta(seconds=self.rng.randrange(20, 90)),
                         self.rng.randrange(1, 30), transaction_id=order, source=self.rng.choice(["OPPUI", "OPPUI", "OPP"]),
                         amount=float(card["Amount"]), eci=debit_eci, cvv="" if three_ds else "M",
                         descriptor=kind == "approved")
        for step in (risk, secure):
            if step is not None:
                step["ReferenceId"] = debit["UniqueId"]
        return debit

    def preauth(self, merchant: Merchant, *, follow_up: str, declined: bool = False) -> None:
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
        later = datetime.strptime(pa["RequestTimestamp"], "%Y-%m-%d %H:%M:%S")
        if follow_up == "CP":
            captured = amount if self.rng.random() < 0.7 else round(amount * 0.8, 2)
            self.add(merchant, shopper, "CP", method, APPROVED, later + timedelta(days=1, hours=self.rng.randrange(1, 20)), 0,
                     transaction_id=order, source=self.rng.choice(["OPP", "BIP"]), amount=captured, reference=pa, descriptor=True)
        else:
            self.add(merchant, shopper, "RV", method, APPROVED, later + timedelta(minutes=self.rng.randrange(1, 30)), 0,
                     transaction_id=order, source="OPP", amount=amount, amount_column="Debit", reference=pa)

    def refund(self, merchant: Merchant, debit: Row) -> None:
        shopper = {k: debit[k] for k in ("CustomerCountry", "AccountCountry", "AccountNumberLast4", "AccountHolder",
                                          "Brand", "Bin", "Ip", "IpCountry")}
        when = datetime.strptime(debit["RequestTimestamp"], "%Y-%m-%d %H:%M:%S") + timedelta(days=2, hours=3)
        self.add(merchant, shopper, "RF", debit["PaymentMethod"], APPROVED, when, 2, transaction_id=debit["TransactionId"],
                 source="OPP", amount=float(debit["Credit"]), amount_column="Debit", reference=debit)

    def registration(self, merchant: Merchant, *, declined: bool = False) -> None:
        """RG stores the card (zero amount); CF confirms it."""
        card = self.draw(merchant, "error" if declined else "approved")
        shopper, t, order = self.shopper(merchant, card), self.timestamp(), self.order_id()
        rg = self.add(merchant, shopper, "RG", card["CardType"], error_codes(card["Errors"]) if declined else APPROVED, t,
                      self.rng.randrange(2, 30), transaction_id=order, source="OPPUI", amount=0.0, with_currency=False)
        if not declined:
            self.add(merchant, shopper, "CF", card["CardType"], APPROVED, t + timedelta(seconds=40), 0, transaction_id=order,
                     source="SYSTEM", amount=0.0, reference=rg, with_currency=False)

    def build(self) -> list[Row]:
        m = self.merchants
        approved = [
            self.purchase(m[0], three_ds=True, kind="approved"),
            self.purchase(m[1], three_ds=True, kind="approved", frictionless=True),
            self.purchase(m[2], three_ds=True, kind="approved"),
            self.purchase(m[3], three_ds=True, kind="approved"),
            self.purchase(m[0], three_ds=True, kind="approved", frictionless=True),
        ]
        self.purchase(m[1], three_ds=True, kind="fraud")
        self.purchase(m[3], three_ds=True, kind="fraud")
        self.purchase(m[2], three_ds=False, kind="approved")
        self.purchase(m[0], three_ds=False, kind="approved")
        for merchant in (m[0], m[1], m[3], m[2]):
            self.purchase(merchant, three_ds=False, kind="error")
        self.preauth(m[3], follow_up="CP")
        self.preauth(m[0], follow_up="CP")
        self.preauth(m[1], follow_up="RV")
        self.preauth(m[2], follow_up="RV", declined=True)
        self.registration(m[3])
        self.registration(m[1], declined=True)
        self.refund(m[3], approved[3])
        self.rows.sort(key=lambda r: (r["RequestTimestamp"], r["ShortId"]))
        return self.rows


def write_csv(rows: list[Row], path: Path) -> None:
    with path.open("w", encoding="utf-8", newline="") as fh:
        writer = csv.writer(fh, delimiter=";", lineterminator="\n")
        writer.writerow(COLUMNS)
        writer.writerows([row[c] for c in COLUMNS] for row in rows)


def sql_value(column: str, value: str) -> str:
    if value == "":
        return "NULL"
    if column in {"Debit", "Credit"}:
        return value
    return "N'" + value.replace("'", "''") + "'"


def write_sql(rows: list[Row], path: Path, seed: int) -> None:
    ordered = [r for r in rows if not r["ReferenceId"]] + [r for r in rows if r["ReferenceId"]]  # FK order
    columns = ",".join(COLUMNS)
    lines = [
        f"-- Card-transaction seed (50 rows). Generated by generator/generate_card_transactions.py, seed {seed}.",
        "-- Sources: TabFormer (Apache-2.0), PaySim (CC BY-SA 4.0), synthetic gateway lifecycle.",
        "USE Iso20022;",
        "GO",
        *(f"INSERT INTO dbo.CARD_TRANSACTION ({columns}) VALUES ({','.join(sql_value(c, r[c]) for c in COLUMNS)});"
          for r in ordered),
        "GO",
    ]
    path.write_text("\n".join(lines) + "\n", encoding="utf-8")


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--seed", type=int, default=DEFAULT_SEED)
    parser.add_argument("--root", type=Path, default=Path(__file__).resolve().parent.parent)
    args = parser.parse_args()

    reference = args.root / "generator" / "reference"
    rows = Generator(args.seed, reference / "sources").build()
    write_csv(rows, reference / "card_transactions_sample.csv")
    write_sql(rows, args.root / "sql" / "03_seed_card_transactions.sql", args.seed)
    types: dict[str, int] = {}
    for r in rows:
        types[r["PaymentType"]] = types.get(r["PaymentType"], 0) + 1
    print(f"{len(rows)} rows; {sum(r['Result'] == 'NOK' for r in rows)} NOK; by type {dict(sorted(types.items()))}")


if __name__ == "__main__":
    main()
