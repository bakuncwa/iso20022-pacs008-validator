-include .env
export

N ?= 5000
RUN ?= run-001
RATE ?= 0.10
CONSUMERS ?= 8

.PHONY: build generate inject validate test api bench db-up db-init db-down card-sources card-seed card-test sentiment-test sentiment-app

build:
	dotnet build

# Rebuild generator/reference/sources/ from the Kaggle downloads (TabFormer folder, PaySim CSV).
card-sources:
	python3 generator/extract_card_sources.py "$(TABFORMER_DIR)" "$(PAYSIM_CSV)"

# Card-transaction seed and pacs.008 settlements (deterministic).
card-seed:
	python3 generator/generate_card_transactions.py
	python3 generator/generate_card_settlements.py

# Card guardrails, anomaly/decline models, merchant-day monitor and settlement checks.
card-test:
	dotnet test tests/Iso20022.Cards.Tests

generate:
	./generator/run_rapide.sh $(N) $(RUN)

inject:
	dotnet run --project src/Iso20022.Injector -- --run $(RUN) --rate $(RATE)

validate:
	dotnet run --project src/Iso20022.Worker -- --run $(RUN) --consumers $(CONSUMERS)

test:
	dotnet test

api:
	dotnet run --project src/Iso20022.Api

bench:
	dotnet run -c Release --project tests/Iso20022.Benchmarks

db-up:
	docker compose up -d sql

db-init:
	docker compose exec sql /opt/mssql-tools18/bin/sqlcmd -C -b -S localhost -U sa -P "$(MSSQL_SA_PASSWORD)" -i /sql/01_schema.sql -i /sql/02_seed.sql -i /sql/03_seed_card_transactions.sql -i /sql/04_seed_card_settlements.sql -i /sql/05_model_registry.sql

db-down:
	docker compose down

# PROG 2200 payment sentiment model (prog2200/). The app runs on Windows only; the tests run anywhere.
sentiment-test:
	dotnet test prog2200/tests/Iso20022.Sentiment.Tests

sentiment-app:
	dotnet run --project prog2200/src/Iso20022.Sentiment.App
