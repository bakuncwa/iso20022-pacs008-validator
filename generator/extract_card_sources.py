#!/usr/bin/env python3
"""Extract the public-dataset rows used by generate_card_transactions.py.

Inputs (Kaggle downloads, not committed):
  TabFormer  ealtman2019/credit-card-transactions  credit_card_transactions-ibm_v2.csv, sd254_cards.csv  (Apache-2.0)
  PaySim     ealaxi/paysim1                        PS_20174392719_1491204439457_log.csv               (CC BY-SA 4.0)

Outputs (committed): generator/reference/sources/tabformer_online_extract.csv, paysim_payment_extract.csv

Usage: python3 generator/extract_card_sources.py TABFORMER_DIR PAYSIM_CSV
"""
from __future__ import annotations

import argparse
import csv
import random
from pathlib import Path

SEED = 2026
WINDOW_STEPS = 672  # PaySim steps are hours; 672 = the seed's 28-day window
PAYSIM_ROWS = 2600
MIN_AMOUNT = 1.00  # drop sub-unit TabFormer amounts
PER_CLASS = {"approved": 600, "error": 140, "fraud": 40}
MERCHANT_MCC = {
    "contoso": {"5651"},
    "fabrikam": {"5192", "5942"},
    "northwind": {"5814"},
    "tailspin": {"4722", "4511"},
}
MCC_MERCHANT = {mcc: key for key, codes in MERCHANT_MCC.items() for mcc in codes}
ANY_CHANNEL = {"northwind"}  # TabFormer has no non-fraud online rows for MCC 5814
BRANDS = {"Visa": "VISA", "Mastercard": "MASTER"}
TABFORMER_COLUMNS = ["SourceLine", "Merchant", "MCC", "Amount", "Brand", "CardType", "Errors", "IsFraud"]


class Reservoir:
    """Fixed-size uniform sample of a stream (Algorithm R), seeded for repeatability."""

    def __init__(self, size: int, rng: random.Random) -> None:
        self.size, self.rng, self.seen, self.items = size, rng, 0, []

    def offer(self, item: list[str]) -> None:
        self.seen += 1
        if len(self.items) < self.size:
            self.items.append(item)
        elif (j := self.rng.randrange(self.seen)) < self.size:
            self.items[j] = item


def outcome(errors: str, fraud: str) -> str:
    return "fraud" if fraud == "Yes" else "error" if errors else "approved"


def extract_tabformer(folder: Path, rng: random.Random) -> list[list[str]]:
    with (folder / "sd254_cards.csv").open(newline="") as fh:
        cards = {(r["User"], r["CARD INDEX"]): (r["Card Brand"], r["Card Type"]) for r in csv.DictReader(fh)}
    pools = {(m, c): Reservoir(n, rng) for m in MERCHANT_MCC for c, n in PER_CLASS.items()}
    with (folder / "credit_card_transactions-ibm_v2.csv").open(newline="") as fh:
        reader = csv.reader(fh)
        next(reader)
        for line, row in enumerate(reader, start=2):
            user, card, _, _, _, _, amount, channel, _, _, _, _, mcc, errors, fraud = row
            merchant = MCC_MERCHANT.get(mcc)
            if merchant is None or float(amount.lstrip("$")) < MIN_AMOUNT:
                continue
            if channel != "Online Transaction" and merchant not in ANY_CHANNEL:
                continue
            brand, card_type = cards[(user, card)]
            if brand not in BRANDS:
                continue
            pools[(merchant, outcome(errors, fraud))].offer([
                str(line), merchant, mcc, amount.lstrip("$"), BRANDS[brand],
                "CC" if card_type == "Credit" else "DC", errors.split(",")[0], fraud,
            ])
    return sorted((row for pool in pools.values() for row in pool.items), key=lambda r: int(r[0]))


def extract_paysim(path: Path, rng: random.Random) -> list[list[str]]:
    pool = Reservoir(PAYSIM_ROWS, rng)
    with path.open(newline="") as fh:
        reader = csv.reader(fh)
        next(reader)
        for line, row in enumerate(reader, start=2):
            step = int(row[0])
            if step > WINDOW_STEPS:
                break  # the log is ordered by step
            if row[1] == "PAYMENT":
                pool.offer([str(line), row[0], row[2]])
    return sorted(pool.items, key=lambda r: int(r[0]))


def write(path: Path, header: list[str], rows: list[list[str]]) -> None:
    with path.open("w", newline="", encoding="utf-8") as fh:
        writer = csv.writer(fh, lineterminator="\n")
        writer.writerow(header)
        writer.writerows(rows)


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("tabformer_dir", type=Path)
    parser.add_argument("paysim_csv", type=Path)
    args = parser.parse_args()

    out = Path(__file__).resolve().parent / "reference" / "sources"
    out.mkdir(parents=True, exist_ok=True)
    tabformer = extract_tabformer(args.tabformer_dir, random.Random(SEED))
    paysim = extract_paysim(args.paysim_csv, random.Random(SEED + 1))
    write(out / "tabformer_online_extract.csv", TABFORMER_COLUMNS, tabformer)
    write(out / "paysim_payment_extract.csv", ["SourceLine", "Step", "Amount"], paysim)
    print(f"tabformer: {len(tabformer)} rows; paysim: {len(paysim)} rows -> {out}")


if __name__ == "__main__":
    main()
