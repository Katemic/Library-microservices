# Loan Microservice

Loan keeps track of the library's physical copies and who has them.

It owns three things:

- **Copies** (inventory): each physical copy of a Catalog item, with a barcode, a placement and a status.
- **Loans**: borrowing and returning a copy, and marking loans overdue.
- **Fines**: created when a loan becomes overdue.

It is a .NET 8 REST API with its own MySQL database. It talks to the other services only through RabbitMQ.

## Quick start

You need Docker Desktop running. Run the commands from the **repository root**.

1. Copy `.env.example` to `.env` and fill in the values. For the command below you need at least the RabbitMQ, Catalog, Loan and Keycloak ones. `.env` is in `.gitignore`, so it is never committed.
2. Start Loan and what it needs:

   ```
   docker compose up -d --build loan-api catalog-api library-keycloak
   ```

   This also starts RabbitMQ and Loan's MySQL database, and runs the Flyway migrations. Catalog is included because Loan only accepts items that Catalog has sent it. Run `docker compose up -d --build` to start the whole system instead.

3. Check that it is running:

   | What | Address |
   |---|---|
   | Health check | http://localhost:18082/health |
   | Swagger | http://localhost:18082/swagger |
   | MySQL (from your PC) | `localhost:3308`, database `loan_write`, user `loan_user` |

Through the Kubernetes API gateway the same endpoints are at `http://localhost:30080/api/v1/...`.

## Trying it out

All endpoints need a Keycloak access token, except reading copies. In Swagger, click **Authorize** and paste the token.

A normal flow looks like this:

1. **Create an item in Catalog** (as admin). Catalog sends a `catalog.item.added` event, and after a moment the item shows up in `GET /api/v1/catalogitems`.
2. **Add a copy** (as admin):

   ```json
   POST /api/v1/inventory
   { "itemId": 101, "barcode": "BC-0001", "placement": "Shelf A1" }
   ```

3. **Borrow it**. Leave out `inventoryId` and the first available copy is used:

   ```json
   POST /api/v1/loans
   { "itemId": 101, "loanerId": 1 }
   ```

4. **Return it**: `POST /api/v1/loans/{id}/return`

## Endpoints

All paths start with `/api/v1`.

| Method | Path | Who | What it does |
|---|---|---|---|
| GET | `/loans` | member | Your loans (admins see all) |
| GET | `/loans/{id}` | member | One loan |
| GET | `/loans/loaner/{loanerId}` | member | All loans of one loaner |
| POST | `/loans` | member | Borrow a copy |
| POST | `/loans/{id}/return` | member | Return a loan |
| GET | `/inventory` | anyone | All copies |
| GET | `/inventory/{id}` | anyone | One copy |
| GET | `/inventory/item/{itemId}` | anyone | All copies of one item |
| POST | `/inventory` | admin | Add a copy |
| PUT | `/inventory/{id}` | admin | Change a copy's status, barcode or placement |
| DELETE | `/inventory/{id}` | admin | Remove a copy |
| GET | `/fines` | member | Your fines (admins see all) |
| POST | `/fines/{id}/pay` | admin | Mark a fine as paid |
| GET | `/catalogitems` | admin | Items Loan has received from Catalog |
| GET | `/catalogitems/{id}` | admin | One of those items |

"Member" means a logged-in user or admin. Members can only see and change their own loans and fines.

## Business rules

- **Borrowing** needs an available copy of the item. You can ask for a specific copy with `inventoryId`; otherwise the first available one is used. If the item has no copies, or all are taken, the answer is `409 Conflict`.
- **Item rules**: loans and copies can only be created for items Catalog has sent to Loan. An unknown item gives `404`, an item deleted in Catalog gives `409`.
- **Dates** are set by the server. A loan is due after 30 days.
- **Returning** sets the loan to Returned and makes the copy Available again. Overdue loans can be returned too. Returning twice gives `409`.
- **Overdue check**: every 10 seconds a background job marks active loans past their due date as Overdue and gives each a fine of 10.00. The fine must be paid within 14 days, otherwise it becomes Overdue as well.
- **Copies** need a barcode no other copy has. A copy cannot be deleted while it is on loan.
- Two people cannot get the same copy at the same time: a copy is only claimed if it is still Available at that moment.

## Events (RabbitMQ)

**Loan listens to** Catalog's `catalog.events` exchange on the queue `loan.catalog.items` (routing key `catalog.item.*`). It stores each item's name, version and whether it is deleted. Older versions are ignored, so duplicates and out-of-order messages do no harm.

**Loan publishes** to the `loan.events` topic exchange:

| Event | When | Used by |
|---|---|---|
| `Loan.Created` | A loan is created | Recommendation |
| `Loan.Returned` | A loan is returned | Notification |
| `Loan.Overdue` | A loan passes its due date | Notification |
| `Inventory.Created` / `Updated` / `Deleted` | A copy is added, changed (also when loaned or returned) or removed | Reservation |
| `Fine.Created` / `Fine.Overdue` / `Fine.Paid` | A fine is created, not paid in time, or paid | Notification |

The message classes are in [Messaging/Contracts.cs](Messaging/Contracts.cs).

## Database

MySQL 8.4, database `loan_write`. The tables are `loan`, `inventory`, `fine` and `item` (Loan's copy of Catalog items).

Schema changes are Flyway migrations in [Database/Migrations](Database/Migrations). To change the schema, add a new file named `V<next number>__description.sql`. Never edit a migration that has already run.

## Settings

Set them in `appsettings.json` or as environment variables (use `__` for nesting, e.g. `Loan__LoanPeriodDays`).

| Setting | Default | Meaning |
|---|---|---|
| `ConnectionStrings:LoanWrite` | required | MySQL connection string |
| `RabbitMq:Uri` | required | e.g. `amqp://user:pass@rabbitmq:5672/` |
| `RabbitMq:Exchange` | `loan.events` | Where Loan publishes |
| `CatalogRabbitMq:Exchange` | `catalog.events` | Where Catalog publishes |
| `Keycloak:Authority` | `http://localhost:8081/realms/Library` | Token issuer |
| `Keycloak:Audience` | `library-api` | Expected token audience |
| `Loan:LoanPeriodDays` | `30` | Days until a loan is due |
| `Loan:FineAmount` | `10.00` | Fine for an overdue loan |
| `Loan:FinePaymentDays` | `14` | Days to pay a fine |

## Tests

| Project | What it tests | How to run |
|---|---|---|
| [LoanUnitTests](../LoanUnitTests) | Controllers, rules, access checks and the overdue job, using an in-memory SQLite database. No Docker needed. | `dotnet test LoanUnitTests` |
| [LoanReservationSystemTest](../LoanReservationSystemTest) | Loan and Reservation running together in Docker. | See its [README](../LoanReservationSystemTest/README.md) |

Both run in GitHub Actions (`loan-ci.yml` and `system-ci.yml`). On `main`, a new Docker image is only published if both pass.

## Troubleshooting

- **`404 ... unknown: Catalog has not sent it to Loan`**: the item does not exist in Loan yet. Check that Catalog and RabbitMQ are running and that the item shows up in `GET /api/v1/catalogitems`.
- **`401 Unauthorized`**: the token is missing or expired. Get a new one.
- **`403 Forbidden`**: you are trying to see or change someone else's loan, or the endpoint is admin-only.
- **Logs**: `docker compose logs -f loan-api`
