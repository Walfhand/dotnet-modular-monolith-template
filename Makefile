.PHONY: up-all up-backend up-db down mutation-test

up-all:
	docker compose up --build

up-backend:
	docker compose up --build api

up-db:
	docker compose up database

down:
	docker compose down

mutation-test:
	dotnet tool restore
	cd tests/Api.Tests.Unit && dotnet tool run dotnet-stryker -- --config-file ../../stryker-config.json --output ../../StrykerOutput $(if $(MUTATE),--mutate "$(MUTATE)") $(if $(SINCE),--since:$(SINCE))
