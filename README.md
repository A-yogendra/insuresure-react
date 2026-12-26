<div align="center">

# InsureSure · React + ASP.NET Core Web API

**Health insurance from policy purchase to a claim that is ready to approve, as a React single-page app on a REST API.**

[![CI](https://github.com/A-yogendra/insuresure-react/actions/workflows/ci.yml/badge.svg)](https://github.com/A-yogendra/insuresure-react/actions/workflows/ci.yml)
![React](https://img.shields.io/badge/React-19-61DAFB?logo=react&logoColor=black)
![TypeScript](https://img.shields.io/badge/TypeScript-strict-3178C6?logo=typescript&logoColor=white)
![.NET 8](https://img.shields.io/badge/ASP.NET_Core-8_Web_API-512BD4?logo=dotnet&logoColor=white)
![SQL Server](https://img.shields.io/badge/SQL_Server-EF_Core_8-CC2927?logo=microsoftsqlserver&logoColor=white)
![Tests](https://img.shields.io/badge/tests-91_unit_+_37_end--to--end-2ea44f)

<img src="docs/screenshots/claim-details.png" alt="Claim page with a readiness score of 55, bill lines with deductions, the document checklist with a blurry scan flagged, and rule checks" width="900">

</div>

This is the single-page-app version of [InsureSure](https://github.com/A-yogendra/InsureSure). The same tested C# rules engine now sits behind a JWT-secured **ASP.NET Core Web API**, with a **React + TypeScript** frontend for all three roles:

- **Customers** compare plans, buy a policy with a live premium quote, pay (simulated), renew, raise claims, add bill lines, upload documents, and get a **claim readiness report** with a likelihood score, line-by-line payout estimate, action items and a downloadable PDF.
- **Verification officers** work a filterable queue, review the readiness report and documents in a secure viewer, and approve, partially approve or reject with remarks.
- **Administrators** edit every plan, premium rate, disease rule, exclusion, hospital, checklist and scoring setting through a schema-driven editor, with every change in an audit log.

> Preliminary assessment tool only. Final claim decisions belong to the insurer. All data is synthetic.

## Screenshots

| Live premium quote | Readiness report |
|---|---|
| <img src="docs/screenshots/buy-quote.png" alt="Buy wizard with two members and a live annual premium quote" width="440"> | <img src="docs/screenshots/readiness-report.png" alt="Readiness report with score ring, action items and payout table" width="440"> |

| Officer review | Admin editor |
|---|---|
| <img src="docs/screenshots/officer-review.png" alt="Officer review screen with readiness report and decision panel" width="440"> | <img src="docs/screenshots/admin-editor.png" alt="Admin dialog editing an insurance plan's terms" width="440"> |

| Landing | Customer overview |
|---|---|
| <img src="docs/screenshots/landing.png" alt="Landing page with a sample readiness report" width="440"> | <img src="docs/screenshots/customer-dashboard.png" alt="Customer dashboard with cover remaining and recent claims" width="440"> |

## Architecture

```mermaid
flowchart LR
    subgraph Client["client/ · React 19 + TypeScript"]
        R[React Router pages] --> Q[TanStack Query cache]
        Q --> F[fetch client + JWT]
    end
    subgraph Api["InsureSure.Api · ASP.NET Core 8"]
        C[Controllers] --> X[Domain exception → ProblemDetails]
        C --> A[Schema-driven admin tables]
    end
    subgraph Core["InsureSure.Core · pure C#"]
        E[Eligibility · Documents · Payout · Score]
    end
    subgraph Infra["InsureSure.Infrastructure"]
        DB[(SQL Server · EF Core)]
        CV[OpenCvSharp image checks]
        PDF[QuestPDF reports]
    end
    F -- "REST /api" --> C
    C --> Core
    C --> Infra
    Infra --> Core
```

- **Engine reused as is.** `InsureSure.Core` and `InsureSure.Infrastructure` come from the MVC version unchanged, with their 91 xUnit tests (40 data-driven claim scenarios, 43 of 43 problems detected).
- **Thin, explicit API.** Controllers map entities to records in `Contracts/`, enforce ownership on every customer route, and let the engine's domain exceptions become RFC 7807 problem responses with readable messages.
- **Schema-driven admin.** `AdminTableService` describes 11 tables (fields, editors, lookups, validators). The React admin renders lists and forms from that schema, so adding a table is one definition on the server.
- **Secure files.** Uploads are checked for size, extension and magic bytes, stored outside `wwwroot`, and only served after an ownership or staff check; the client fetches them with the token and opens a blob.
- **One deployable.** `npm run build` writes the React app into the API's `wwwroot`, and the API serves it with an SPA fallback.

## Tech stack

| Layer | |
|---|---|
| Frontend | React 19, TypeScript, Vite, Tailwind CSS v4, React Router 7, TanStack Query 5, Lucide icons |
| API | ASP.NET Core 8 Web API, JWT bearer auth, ASP.NET Core Identity, ProblemDetails, Swagger |
| Domain | Pure C# rules engine: eligibility, waiting periods, exclusions, sub-limits, proportionate deductions, co-pay, score |
| Data | EF Core 8, SQL Server (LocalDB for development), idempotent seed with 80 synthetic customers and 400 claims |
| Documents | OpenCvSharp (blur, brightness, resolution), PDFtoImage, QuestPDF |
| Quality | xUnit (91 tests), end-to-end API smoke test (37 checks), GitHub Actions |

## Run it

Prerequisites: .NET 8 SDK, SQL Server LocalDB (comes with Visual Studio), Node.js 20+.

```powershell
git clone https://github.com/A-yogendra/insuresure-react.git
cd insuresure-react

# secrets (never committed)
dotnet user-secrets set "Jwt:Key" "<at least 32 random characters>" --project src/InsureSure.Api
dotnet user-secrets set "Seed:AdminPassword"    "<password>" --project src/InsureSure.Api
dotnet user-secrets set "Seed:OfficerPassword"  "<password>" --project src/InsureSure.Api
dotnet user-secrets set "Seed:CustomerPassword" "<password>" --project src/InsureSure.Api

# API: creates the InsureSureReact database, migrates and seeds on first start
dotnet run --project src/InsureSure.Api          # http://localhost:5080  (Swagger at /swagger)

# client (second terminal)
cd client
npm install
npm run dev                                      # http://localhost:5173, proxies /api to :5080
```

For a single production-style server, run `npm run build` in `client/` and open http://localhost:5080.

### Demo accounts

| Role | Email | Password |
|---|---|---|
| Customer with a ready-made claim | `ravi@insuresure.test` | `Seed:CustomerPassword` |
| Other customers | `priya@`, `suresh@`, `anita@insuresure.test` | `Seed:CustomerPassword` |
| Verification officers | `officer1@`, `officer2@insuresure.test` | `Seed:OfficerPassword` |
| Administrator | `admin@insuresure.test` | `Seed:AdminPassword` |

Ravi's appendicitis claim reproduces the specification's main scenario: **score 55**, insurer pays **₹91,125**, with a missing final bill, a blurry discharge summary detected by OpenCV and a receipts mismatch to fix.

### Tests

```powershell
dotnet test                                      # 91 engine tests

# end-to-end, with the API running:
$env:CUST="..."; $env:OFF="..."; $env:ADM="..."
python tools/smoke_test.py                       # 37 checks across all three roles
```

The smoke test signs in as each role and covers buying and paying for a policy, readiness checks, the PDF report, document access across customers (404), role boundaries (403), upload rejection, officer decisions and their validation, and admin create / update / delete with validation, protected engine settings and the audit log.

## API overview

| Area | Endpoints |
|---|---|
| Auth | `POST /api/auth/login` · `POST /api/auth/register` · `GET /api/auth/me` |
| Plans (public) | `GET /api/plans` · `GET /api/plans/{id}` |
| Policies | `GET /api/policies` · `GET /api/policies/{id}` · `POST /api/policies/quote` · `POST /api/policies` · `POST /api/policies/{id}/pay` · `POST /api/policies/{id}/renewal/preview` · `POST /api/policies/{id}/renewal` |
| Claims | `GET/POST /api/claims` · `GET/PUT /api/claims/{id}` · `POST /api/claims/{id}/bill-items` · `POST /api/claims/{id}/documents` · `POST /api/claims/{id}/check` · `POST /api/claims/{id}/submit` · `GET /api/claims/{id}/report(.pdf)` |
| Officer | `GET /api/officer/queue` · `GET /api/officer/claims/{id}` · `POST .../assign` · `POST .../decision` |
| Admin | `GET /api/admin/tables` · `GET/POST /api/admin/tables/{name}` · `GET/PUT/DELETE /api/admin/tables/{name}/{key}` · `GET /api/admin/audit` |

The full, typed contract is available in Swagger at `/swagger` in development.

## Project layout

```
client/                        React app (pages per role, shared UI and domain components)
src/InsureSure.Api/            Web API: controllers, contracts, auth, error handling, admin tables
src/InsureSure.Core/           entities, enums, rule engines, premium/renewal calculators, report model
src/InsureSure.Infrastructure/ EF Core, migrations, seed, OpenCV checks, QuestPDF, workflow services
tests/InsureSure.Tests/        xUnit
tools/smoke_test.py            end-to-end API check
docs/                          specification, schema summary, screenshots
```
