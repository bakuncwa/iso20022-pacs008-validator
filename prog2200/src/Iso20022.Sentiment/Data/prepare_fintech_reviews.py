#!/usr/bin/env python3
"""Build fintech_reviews_clean.tsv from Kaggle "Philippine FinTech Apple App Store Reviews" (CC0).

Source: bwandowando/philippine-fintech-apple-app-store-reviews, PH_FINTECH_REVIEWS.csv
Label:  1-2 stars -> 0, 4-5 stars -> 1, 3 stars dropped
Filter: card/money topic, English, 4-60 words, no personal data (e-mail, URL, @handle, 6+ digit run), deduplicated
Noise:  rows whose label a 5-fold out-of-fold Naive Bayes model contradicts with p(label) < 0.05 are dropped
Balance: every remaining positive, plus an equal seeded sample of negatives

Usage: python3 prepare_fintech_reviews.py PATH/TO/PH_FINTECH_REVIEWS.csv [--seed S]
"""
from __future__ import annotations

import argparse
import csv
import math
import random
import re
import unicodedata
from collections import Counter
from pathlib import Path

SEED = 2200
FOLDS = 5
NOISE_THRESHOLD = 0.05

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
    text = unicodedata.normalize("NFC", text)
    text = text.translate({0x2018: "'", 0x2019: "'", 0x201C: '"', 0x201D: '"'})
    return re.sub(r"\s+", " ", ALLOWED.sub(" ", text)).strip()


def is_english(text: str) -> bool:
    words = re.findall(r"[a-z']+", text.lower())
    if not words:
        return False
    return sum(w in ENGLISH for w in words) / len(words) >= 0.15 and sum(w in TAGALOG for w in words) / len(words) < 0.05


def label(rating: str) -> int | None:
    stars = int(float(rating))
    return 0 if stars <= 2 else 1 if stars >= 4 else None


def features(text: str) -> set[str]:
    words = re.findall(r"[a-z']+", text.lower())
    return set(words) | {f"{a}_{b}" for a, b in zip(words, words[1:])}


def label_confidence(rows: list[tuple[str, int]], seed: int) -> list[float]:
    """Out-of-fold multinomial Naive Bayes probability of each row's own label."""
    order = list(range(len(rows)))
    random.Random(seed).shuffle(order)
    confidence = [0.0] * len(rows)
    for fold in range(FOLDS):
        held_out = set(order[fold::FOLDS])
        counts, docs = [Counter(), Counter()], [0, 0]
        for i, (text, y) in enumerate(rows):
            if i not in held_out:
                counts[y].update(features(text))
                docs[y] += 1
        vocabulary = len(counts[0].keys() | counts[1].keys())
        totals = [sum(c.values()) + vocabulary for c in counts]
        for i in held_out:
            text, y = rows[i]
            log_p = [math.log(docs[c]) + sum(math.log((counts[c][f] + 1) / totals[c]) for f in features(text)) for c in (0, 1)]
            top = max(log_p)
            p = [math.exp(v - top) for v in log_p]
            confidence[i] = p[y] / sum(p)
    return confidence


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("source", type=Path)
    parser.add_argument("--seed", type=int, default=SEED)
    args = parser.parse_args()

    eligible: list[tuple[str, int]] = []
    seen: set[str] = set()
    dropped = Counter()
    with args.source.open(newline="", encoding="utf-8") as handle:
        for row in csv.DictReader(handle):
            sentiment, raw = label(row["rating"]), row["review"]
            if sentiment is None:
                dropped["3 stars"] += 1
            elif not MONEY.search(raw):
                dropped["off-topic"] += 1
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
                eligible.append((text, sentiment))

    confidence = label_confidence(eligible, args.seed)
    kept: dict[int, list[str]] = {0: [], 1: []}
    for (text, sentiment), p in zip(eligible, confidence):
        if p < NOISE_THRESHOLD:
            dropped[f"label noise ({sentiment})"] += 1
        else:
            kept[sentiment].append(text)

    rng = random.Random(args.seed)
    per_class = min(len(kept[0]), len(kept[1]))
    rows = [(t, 0) for t in rng.sample(kept[0], per_class)] + [(t, 1) for t in rng.sample(kept[1], per_class)]
    rng.shuffle(rows)

    out = Path(__file__).resolve().parent / "fintech_reviews_clean.tsv"
    with out.open("w", encoding="utf-8", newline="\n") as handle:
        handle.write("Comment\tSentiment\n")
        handle.writelines(f"{text}\t{sentiment}\n" for text, sentiment in rows)

    print(f"eligible {len(eligible)}; kept {len(kept[0])} negative, {len(kept[1])} positive; dropped {dict(dropped)}")
    print(f"wrote {len(rows)} rows ({per_class} per class) to {out.name}")


if __name__ == "__main__":
    main()
