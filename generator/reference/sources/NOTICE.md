# Third-party data notice

| File | Derived from | Licence | Changes |
|------|--------------|---------|---------|
| `tabformer_online_extract.csv` | IBM TabFormer credit-card transactions (Padhi et al., 2021), Kaggle `ealtman2019/credit-card-transactions` | Apache License 2.0 | Filtered (online channel except MCC 5814, Visa/Mastercard, amount ≥ 1.00, six MCCs), stratified reservoir sample, columns reduced; card numbers, user and merchant identifiers removed |
| `paysim_payment_extract.csv` | PaySim mobile-money simulation (Lopez-Rojas et al., 2016), Kaggle `ealaxi/paysim1` | CC BY-SA 4.0 | `PAYMENT` rows in steps 1–120, reservoir sample, columns reduced; account identifiers and balances removed |

`SourceLine` is the 1-based line number in the original CSV.

`card_transactions_raw.csv`, `card_ground_truth.csv`, `sql/03_seed_card_transactions.sql` and the settlement outputs built from them incorporate values derived from both extracts. The PaySim-derived portions are adaptations distributed under CC BY-SA 4.0 (https://creativecommons.org/licenses/by-sa/4.0/). TabFormer is distributed under the Apache License 2.0 (https://www.apache.org/licenses/LICENSE-2.0).
