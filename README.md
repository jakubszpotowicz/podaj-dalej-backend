# Podaj Dalej — backend starter

Szkielet backendu dla projektu „Podaj Dalej”: .NET 10, podział warstwowy, PostgreSQL/PostGIS, ASP.NET Core Identity, EF Core oraz Mailpit.

## Struktura

```text
src/
├── PodajDalej.Api/             # HTTP API, konfiguracja hosta, health endpoint
├── PodajDalej.Application/    # przypadki użycia i interfejsy (np. IEmailSender)
├── PodajDalej.Domain/         # encje i reguły biznesowe
└── PodajDalej.Infrastructure/ # EF Core, PostgreSQL, Identity, implementacje
```

Zależności są skierowane do środka: `Api -> Application + Infrastructure`, `Infrastructure -> Application + Domain`, `Application -> Domain`. `Domain` nie zależy od pozostałych warstw.

## Wymagania lokalne

- .NET 10 SDK
- Docker Desktop z Docker Compose

## Pierwsze uruchomienie

**Krok 1 — utwórz bazę i Mailpit:**

```bash
docker compose up -d postgres mailpit
```

**Krok 2 — migracje.** Pierwsza migracja (`InitialIdentitySchema`) jest już w repozytorium, API zastosuje ją samo przy starcie. Nową migrację po zmianie modelu dodasz tak:

```bash
dotnet tool restore
dotnet ef migrations add NazwaMigracji \
  --project src/PodajDalej.Infrastructure \
  --startup-project src/PodajDalej.Api \
  --output-dir Persistence/Migrations
```

**Krok 3 — uruchom całość:**

```bash
docker compose up --build
```

API przy starcie wykonuje `Database.MigrateAsync()`, więc zastosuje zapisane migracje.

## Adresy lokalne

| Usługa | Adres |
|---|---|
| API | http://localhost:5080 |
| Health | http://localhost:5080/health |
| OpenAPI (Development) | http://localhost:5080/openapi/v1.json |
| Mailpit UI | http://localhost:8025 |
| Mailpit SMTP | localhost:1025 |
| PostgreSQL | localhost:5432 |

Z poziomu kontenera API SMTP ma host `mailpit`, a PostgreSQL host `postgres`.

## EF Core i Identity

`ApplicationDbContext` dziedziczy po `IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>`. EF Core mapuje standardowe tabele ASP.NET Core Identity (m.in. `AspNetUsers`, `AspNetRoles`, `AspNetUserRoles`, `AspNetUserClaims`, `AspNetUserLogins`, `AspNetUserTokens`, `AspNetRoleClaims`).

Wstępna konfiguracja Identity odzwierciedla ustalone wymagania projektu:

- unikalny adres e-mail,
- potwierdzenie e-mail wymagane do zalogowania,
- hasło minimum 8 znaków,
- blokada po 5 nieudanych próbach na 15 minut.

To jest warstwa trwałości i konfiguracja Identity, a nie gotowa implementacja całego logowania. Endpointy rejestracji, potwierdzania adresu, JWT, rotacji refresh tokenów i resetu hasła powinny zostać zaimplementowane w ramach US-001, US-002 i US-004.

## Mailpit

Mailpit jest już uruchamiany przez Compose. Panel wiadomości: http://localhost:8025. SMTP w sieci Compose: `mailpit:1025` (bez TLS, bez uwierzytelnienia — wyłącznie lokalnie). W warstwie Application znajduje się `IEmailSender`; implementacja SMTP może zostać dodana przez Michała w zadaniu rejestracji / powiadomień.

## Ważne zasady

- Dane logowania w `compose.yaml` są wyłącznie lokalnymi wartościami deweloperskimi. Nie używaj ich w produkcji.
- Nie commituj pliku `.env` ani sekretów.
- Migrations są przechowywane w projekcie `PodajDalej.Infrastructure`.
- Nie dodawaj migracji przez `EnsureCreated()`: projekt korzysta z EF Core Migrations.
- Obrazy w Compose są przypięte do wersji/tagów — nie używamy `latest`.

## Co jest przygotowane, a co zostaje do implementacji

Przygotowane: solution i cztery projekty, kierunek referencji, API host, health endpoint, PostgreSQL/PostGIS, Mailpit, konfiguracja Npgsql/EF Core, kontekst Identity z kluczem `Guid`, polityka Identity, fabryka design-time do migracji, interfejs e-mail.

Do zrobienia w kolejnych historyjkach: dodać encje domenowe i ich konfiguracje; implementację SMTP `IEmailSender`; endpointy rejestracji/logowania/resetu; JWT/refresh tokeny; testy jednostkowe i integracyjne; RustFS i frontend w Compose.

## Powiązane repozytoria

- Frontend: https://github.com/jakubszpotowicz/podaj-dalej-frontend
- Dokumentacja: https://github.com/jakubszpotowicz/podaj-dalej-documentation
