\# Flagship Payments



!\[CI](https://github.com/bearded-elino/flagship-payments/actions/workflows/ci.yml/badge.svg)



A payments backend built as a modular monolith in ASP.NET Core: double-entry ledger,

idempotent transfers, webhooks, reconciliation, mandates and loans.



\## Status

Week 1: Ledger module done and tested. Payments module next.



\## Architecture rules (enforced by tests)

\- A module references only other modules' Contracts, never Core or Infrastructure.

\- Core types are internal. One DbContext and one database schema per module.



\## Run locally

1\. `docker run --name flagship-pg -e POSTGRES\_USER=flagship -e POSTGRES\_PASSWORD=flagship\_dev -e POSTGRES\_DB=flagship -p 5432:5432 -d postgres:17`

2\. `dotnet ef database update --project src/Modules/Ledger/Ledger.Infrastructure --startup-project src/Host`

3\. `dotnet run --project src/Host`



\## Failure scenarios handled

\- \[x] Unbalanced postings are rejected

\- \[x] Duplicate reference is rejected without moving money

\- \[x] 50 parallel debits on one account never overdraw it

\- \[x] Opposite-direction transfers do not deadlock

\- \[ ] Same idempotency key retried (Payments)

\- \[ ] Provider timeout leaves the transfer Pending (Payments)

\- \[ ] Duplicate and out-of-order webhooks (Providers)

