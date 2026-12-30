# Notatki integracyjne dla zespołu

- Ten pakiet jest starterem do repozytorium `podaj-dalej-backend`, a nie gotową aplikacją biznesową.
- Warstwy: Api / Application / Domain / Infrastructure.
- Infrastructure zawiera `ApplicationDbContext` oparty na Identity i Npgsql.
- Typ klucza Identity: `Guid` — używaj go konsekwentnie w przyszłych encjach i relacjach.
- Pierwsza migracja EF Core (`InitialIdentitySchema`) jest już w repozytorium. Nie generuj jej drugi raz.
- Compose uruchamia: PostgreSQL z PostGIS, Mailpit i API.
- Kontener API stosuje migracje automatycznie przez `Database.MigrateAsync()`.
- Adresy lokalne: API 5080 (w kontenerze 8080), Mailpit UI 8025, SMTP 1025, Postgres 5432.
- Rejestracja i logowanie pozostają do implementacji w osobnych zadaniach; nie traktuj tego startera jako gotowego systemu auth.
