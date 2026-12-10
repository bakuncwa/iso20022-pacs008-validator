#!/usr/bin/env python3
"""Build fintech_reviews_clean.tsv from the Kaggle "Philippine FinTech Apple App Store Reviews" dataset.

Source: bwandowando/philippine-fintech-apple-app-store-reviews (CC0: Public Domain), file PH_FINTECH_REVIEWS.csv:
about 40,000 App Store reviews of 32 Philippine e-wallet, payment and banking apps, each with a 1-5 star rating.
Download it from https://www.kaggle.com/datasets/bwandowando/philippine-fintech-apple-app-store-reviews

The star rating is the label (the reviewer's own verdict, so nothing is hand-labelled):
1-2 stars -> 0 (negative), 4-5 stars -> 1 (positive), 3 stars dropped as mixed.

A review is kept only if it
- is about a card or money movement (transfer, payment, card, refund, cash-in, fee, balance, ...);
- reads as English (the source also has Tagalog and Taglish reviews);
- has 4 to 60 words after cleaning;
- contains nothing that looks like personal data: no e-mail, URL, @handle or run of 6+ digits (phone,
  account and reference numbers). User names, user IDs, dates and titles are never read into the output.

Cleaning: Unicode NFC, emoji and other symbols removed, whitespace collapsed, case-insensitive duplicates dropped.
The classes are balanced: every eligible positive review is kept (they are the scarcer class) and the same number
of negative reviews is sampled with a fixed seed. Result: 4,256 rows, 2,128 per class.

Usage: python3 prepare_fintech_reviews.py PATH/TO/PH_FINTECH_REVIEWS.csv [--per-class N] [--seed S]
Writes fintech_reviews_clean.tsv next to this script. Standard library only; output is repeatable.
"""
from __future__ import annotations

import argparse
import csv
import random
import re
import unicodedata
from pathlib import Path

PER_CLASS = 0  # 0 = every eligible review of the smaller class (2,128 positives), balanced
SEED = 2200

MONEY = re.compile(
    r"\b(transfer\w*|transaction\w*|payments?|pay|paid|paying|cards?|refund\w*|cash[- ]?in|cash[- ]?out|send|sent|"
    r"sending|fees?|deduct\w*|charg\w*|money|balance|withdraw\w*|deposit\w*|load|loaded|bills?|otp|declin\w*|"
    r"revers\w*|debit|credit|wallet|remit\w*|purchase\w*|bank)\b", re.I)
PERSONAL = re.compile(r"[\w.+-]+@[\w-]+\.[\w.]+|https?://|www\.|@\w|\d[\d\s-]{4,}\d")
ENGLISH = set("the a an and to is it i my was of for in on this that not but with app can you have be are they "
              "money me so very no when why".split())
TAGALOG = set("ang ng mga sa na ko ako hindi yung po pa lang naman kasi talaga wala nga ba din rin kayo niyo".split())
ALLOWED = re.compile(r"[^A-Za-z0-9 .,!?'\"()&%:;/₱$-]")


def clean(text: str) -> str:
    text = unicodedata.normalize("NFC", text).replace("’", "'").replace("‘", "'")
    text = text.replace("“", '"').replace("”", '"')
    text = ALLOWED.sub(" ", text)
    return re.sub(r"\s+", " ", text).strip()


def is_english(text: str) -> bool:
    words = re.findall(r"[a-z']+", text.lower())
    if not words:
        return False
    english = sum(w in ENGLISH for w in words) / len(words)
    tagalog = sum(w in TAGALOG for w in words) / len(words)
    return english >= 0.15 and tagalog < 0.05


def label(rating: str) -> int | None:
    stars = int(float(rating))
    return 0 if stars <= 2 else 1 if stars >= 4 else None


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("source", type=Path)
    parser.add_argument("--per-class", type=int, default=PER_CLASS)
    parser.add_argument("--seed", type=int, default=SEED)
    args = parser.parse_args()

    kept: dict[int, list[str]] = {0: [], 1: []}
    seen: set[str] = set()
    dropped = {"3 stars": 0, "not money": 0, "personal data": 0, "not English": 0, "length": 0, "duplicate": 0}
    with args.source.open(newline="", encoding="utf-8") as handle:
        for row in csv.DictReader(handle):
            sentiment = label(row["rating"])
            raw = row["review"]
            if sentiment is None:
                dropped["3 stars"] += 1
            elif not MONEY.search(raw):
                dropped["not money"] += 1
            elif PERSONAL.search(raw):
                dropped["personal data"] += 1
            elif not is_english(text := clean(raw)):
                dropped["not English"] += 1
            elif not 4 <= len(text.split()) <= 60:
                dropped["length"] += 1
            elif text.lower() in seen:
                dropped["duplicate"] += 1
            else:
                seen.add(text.lower())
                kept[sentiment].append(text)

    rng = random.Random(args.seed)
    per_class = min(len(kept[0]), len(kept[1]))
    if args.per_class > 0:
        per_class = min(per_class, args.per_class)
    rows = [(t, 0) for t in rng.sample(kept[0], per_class)] + [(t, 1) for t in rng.sample(kept[1], per_class)]
    rng.shuffle(rows)

    out = Path(__file__).resolve().parent / "fintech_reviews_clean.tsv"
    with out.open("w", encoding="utf-8", newline="\n") as handle:
        handle.write("Comment\tSentiment\n")
        handle.writelines(f"{text}\t{sentiment}\n" for text, sentiment in rows)

    print(f"eligible: {len(kept[0])} negative, {len(kept[1])} positive; dropped {dropped}")
    print(f"wrote {len(rows)} rows ({per_class} per class) to {out.name}")


if __name__ == "__main__":
    main()
