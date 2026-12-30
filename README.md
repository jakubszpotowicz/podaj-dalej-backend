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
docker compose up -d postgres mailpit rustfs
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
| RustFS (API S3) | http://localhost:9000 |

Z poziomu kontenera API SMTP ma host `mailpit`, a PostgreSQL host `postgres`.

## EF Core i Identity

`ApplicationDbContext` dziedziczy po `IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>`. EF Core mapuje standardowe tabele ASP.NET Core Identity (m.in. `AspNetUsers`, `AspNetRoles`, `AspNetUserRoles`, `AspNetUserClaims`, `AspNetUserLogins`, `AspNetUserTokens`, `AspNetRoleClaims`).

Wstępna konfiguracja Identity odzwierciedla ustalone wymagania projektu:

- unikalny adres e-mail,
- potwierdzenie e-mail wymagane do zalogowania,
- hasło minimum 8 znaków,
- blokada po 5 nieudanych próbach na 15 minut.

Endpointy kont są pod `/api/v1/auth` (US-001, US-002, US-004): rejestracja, potwierdzenie adresu, logowanie, odświeżanie sesji, wylogowanie i reset hasła. Token dostępu (JWT) jest ważny 15 minut, a token odświeżania 14 dni i leży w ciasteczku. Linki z e-maili są ważne 24 godziny. Endpoint tylko dla zalogowanych oznacza się `.RequireAuthorization()`.

## Mailpit

Mailpit jest już uruchamiany przez Compose. Panel wiadomości: http://localhost:8025. SMTP w sieci Compose: `mailpit:1025` (bez TLS, bez uwierzytelnienia — wyłącznie lokalnie). W warstwie Application znajduje się `IEmailSender`, a jego implementacja SMTP to `SmtpEmailSender` w Infrastructure.

## Zdjęcia: RustFS

Backend używa RustFS przez interfejs `IPhotoStorage` (`S3PhotoStorage`). API przy starcie samo tworzy bucket `photos`. RustFS ma dwa adresy: `PhotoStorage:Endpoint` dla API (w Compose `http://rustfs:9000`) i `PhotoStorage:PublicEndpoint` dla przeglądarki (`http://localhost:9000`). Adres jest częścią podpisu, więc linki muszą powstawać dla adresu publicznego.

### Wysyłanie zdjęć i podpięcie do oferty (US-007)

1. Frontend wysyła 1–8 plików w polu `photos` na `POST /api/v1/photos` (formularz `multipart/form-data`, wymagane logowanie) i dostaje listę `{ id, url, thumbnailUrl }`.
2. Przy publikacji oferty (US-029) frontend podaje listę ID zdjęć.
3. Publikacja sprawdza, czy jest ich od 1 do `IPhotoService.MaxPhotosPerOffer` i czy `IPhotoService.ExistsAsync(idWłaściciela, idZdjęcia)` zwraca `true`. ID zdjęć zapisuje w tabeli zdjęć oferty.
4. Przy pokazywaniu oferty linki tworzy `IPhotoService.CreateLinks(idWłaściciela, idZdjęcia)`. Wolno to zrobić **dopiero po sprawdzeniu, że użytkownik może widzieć ofertę**. Linków nie zapisujemy w bazie, bo działają 5 minut.

ID zalogowanego użytkownika zwraca `ClaimsPrincipal.GetUserId()`.

### Wynik testu koncepcji (US-006, ADR-016)

Data: 30.12.2026, obraz `rustfs/rustfs:1.0.7`, klient `AWSSDK.S3` 4.1.100.3. Testy: `tests/PodajDalej.IntegrationTests/Photos/S3PhotoStorageTests.cs`.

| Sprawdzenie | Wynik |
|---|---|
| Utworzenie bucketu | działa |
| Upload JPEG, PNG i WebP, pobrany plik jest identyczny | działa |
| Podpisany URL, domyślnie ważny 5 minut; po terminie 403 | działa |
| Pobranie bez podpisu albo z podpisem innego zdjęcia | odrzucone, 403 |
| Usunięcie pliku | działa, potem 404 |
| Pliki po odtworzeniu kontenera z tym samym wolumenem | zostają |
| Brak nowych URL-i dla ukrytych ofert | do sprawdzenia w US-007, bo oferty jeszcze nie istnieją |
| Uruchomienie testów w CI | do sprawdzenia w US-008 |

## Ważne zasady

- Dane logowania w `compose.yaml` są wyłącznie lokalnymi wartościami deweloperskimi. Nie używaj ich w produkcji.
- Nie commituj pliku `.env` ani sekretów.
- Migrations są przechowywane w projekcie `PodajDalej.Infrastructure`.
- Nie dodawaj migracji przez `EnsureCreated()`: projekt korzysta z EF Core Migrations.
- Obrazy w Compose są przypięte do wersji/tagów — nie używamy `latest`.

## Co jest przygotowane, a co zostaje do implementacji

Przygotowane: solution i cztery projekty, kierunek referencji, API host, health endpoint, PostgreSQL/PostGIS, Mailpit, konfiguracja Npgsql/EF Core, kontekst Identity z kluczem `Guid`, polityka Identity, fabryka design-time do migracji, interfejs e-mail.

Zrobione w kolejnych historyjkach: konta i sesje, wysyłka e-maili, RustFS i zdjęcia, testy jednostkowe i integracyjne.

Do zrobienia: encje domenowe i ich konfiguracje, wspólne zasady API (CORS, rate limiting, Scalar), logi Serilog, frontend w Compose.

## Powiązane repozytoria

- Frontend: https://github.com/jakubszpotowicz/podaj-dalej-frontend
- Dokumentacja: https://github.com/jakubszpotowicz/podaj-dalej-documentation
