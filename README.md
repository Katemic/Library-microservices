# Chapter & Co. — Library Microservices

Chapter & Co. is a distributed library management system developed for the **Development of Large Systems** course. It allows library members to browse books and board games, borrow and return physical copies, manage reservations, view fines and receive personalised recommendations. Administrators can manage catalog items, inventory and members. The system also sends email notifications about relevant library events.

The project is organised as a monorepo containing six independently deployable backend microservices, a React frontend, automated tests and infrastructure configuration. Docker Compose provides the local development environment, while Kubernetes simulates a production-like deployment.

## Contributors

This project was developed as part of the Development of Large Systems course by:

- [Katrine Hansen](https://github.com/Katemic)
- [Frederik Nicolajsen](https://github.com/Cyperf)
- [Magnus Hansen](https://github.com/Magnus-Hansen)
- [Jonas Grønquist](https://github.com/JonasGroenquist)
- [Roman Ghazi](https://github.com/Romanxdev)

## Contents

- [Architecture and services](#architecture)
- [Repository structure](#repository-structure)
- [Getting started — Docker Compose](#getting-started--docker-compose)
- [Local Kubernetes deployment](#local-kubernetes-deployment)
- [Monitoring, logging and autoscaling](#monitoring-logging-and-autoscaling)
- [APIs and event communication](#apis-and-event-communication)
- [Testing](#testing)
- [CI/CD and versioning](#cicd-and-versioning)
- [Troubleshooting](#troubleshooting)
- [Current scope and limitations](#current-scope-and-limitations)

## Architecture

The frontend communicates with backend services through REST and GraphQL. In Kubernetes, Kong acts as the API gateway; in Docker Compose, the frontend calls the APIs directly. Keycloak handles authentication using OpenID Connect and JWT access tokens. Backend services enforce their own authorization rules and primarily communicate asynchronously through RabbitMQ.

```mermaid
flowchart TD
    UI[React frontend] -->|OIDC / PKCE| KC[Keycloak]
    UI -->|REST / GraphQL| GW[Kong - Kubernetes only]
    GW --> C[Catalog]
    GW --> L[Loan]
    GW --> R[Reservation]
    GW --> U[User]
    GW --> REC[Recommendation]
    C --> CDB[(MySQL + MongoDB)]
    L --> LDB[(MySQL)]
    R --> RDB[(MySQL)]
    U --> UDB[(MySQL)]
    REC --> GDB[(Neo4j)]
    REC --> AI[Ollama]
    C --> MQ[RabbitMQ]
    U --> MQ
    L <--> MQ
    R <--> MQ
    MQ --> REC
    MQ --> N[Notification worker]
    N --> NDB[(MySQL)]
    N --> B[Brevo email API]
```

Each service owns its data. Services maintain local projections of information received through events rather than accessing other services' databases directly.

| Microservice | Responsibility | Storage / API | Documentation |
| --- | --- | --- | --- |
| Catalog | Books, board games and metadata; catalog search and administration | MySQL + MongoDB / GraphQL | [Catalog](Catalog/README.md) |
| Loan | Physical inventory, availability, loans, returns and fines | MySQL / REST | [Loan](Loan/README.md) |
| Reservation | Reservation lifecycle, queue positions and local inventory projections | MySQL / REST | [Reservation](ReservationAPIMicroservice/README.MD) |
| User | Member profiles and integration with Keycloak | MySQL / REST | [UserService](UserService/README.md) |
| Recommendation | Graph-based recommendations and AI ranking/explanations | Neo4j / REST, Ollama | [Recommendation](Recommendation/README.md) |
| Notification | Event-driven email notifications, recipient projections and deduplication | MySQL / RabbitMQ, Brevo | [Notification](Notification/readme.md) |

**Implemented patterns:** CQRS in Catalog (MySQL write model, MongoDB read model), transactional outbox in Catalog and User, versioned snapshots, tombstones/soft deletion, idempotent operations and version checks to handle duplicate or out-of-order events. Asynchronous projections are eventually consistent.

### Technology stack

- C#, ASP.NET Core (.NET 8, 9 and 10), Entity Framework Core, Hot Chocolate GraphQL.
- React 19, Vite, JavaScript and NGINX for the containerized frontend.
- MySQL 8.4, MongoDB 8, Neo4j 5; Flyway and EF Core migrations.
- RabbitMQ 4, Keycloak, Kong, Ollama (Llama 3.2) and Brevo.
- Docker, Kubernetes, KEDA, Metrics Server, Prometheus, Grafana, Loki and Alloy.
- MSTest, Testcontainers, Node.js test runner, GitHub Actions and SonarQube Cloud.

## Repository structure

```text
Library-microservices/
├── Catalog/                       # GraphQL API and outbox worker
├── Loan/                          # Loans, inventory and fines
├── ReservationAPIMicroservice/    # Reservations and event consumers
├── UserService/                   # Member profiles, Keycloak realm and migrations
├── Recommendation/                # Neo4j and Ollama integration
├── Notification/                  # Email notification worker
├── Frontend/                      # React application and frontend tests
├── Catalog.Tests/                 # Catalog tests
├── LoanUnitTests/                 # Loan tests
├── ReservationAPIMicroserviceTests/ # Reservation unit and integration tests
├── User.UnitTests/                # User unit tests
├── UserService.SecurityTests/     # Authentication and authorization tests
├── Recommendation.UnitTest/       # Recommendation unit tests
├── Recommendation.IntegrationTests/ # RabbitMQ and Neo4j integration tests
├── LoanReservationSystemTest/     # Cross-service cooperation tests
├── kubernetes/                    # Kubernetes manifests, migrations and monitoring
├── scripts/                       # Load testing and Keycloak configuration utilities
├── .github/workflows/             # CI/CD and static analysis workflows
├── .env.example                   # Shared environment variable template
├── docker-compose.yaml            # Full development environment
├── compose.integration.yaml       # Backend integration environment
├── compose.system-auth.yaml       # Isolated authentication overlay for system tests
└── Library-microservices.sln       # .NET solution
```

## Getting started — Docker Compose

### 1. Prerequisites

- Git and Docker Desktop (or Docker Engine with Docker Compose v2). Docker must be running.
- Internet access for the initial image pulls and Ollama model download, and sufficient RAM and disk space for the databases, containers and model.
- For development outside containers: .NET SDKs/runtimes 8, 9 and 10, and Node.js 22.12+ with npm.
- For Kubernetes only: a local Kubernetes cluster (e.g. Docker Desktop) and `kubectl`.

Run commands from the repository root unless stated otherwise. The examples use Bash/Git Bash syntax; single-line commands also work in PowerShell.

### 2. Configure environment variables

Clone the repository or extract the source archive, open the repository root and copy the provided template:

```bash
cp .env.example .env
```

In PowerShell: `Copy-Item .env.example .env`.

Fill in `.env` before starting the system. The example contains empty values, not ready-to-use credentials.

| Variables | Configuration |
| --- | --- |
| `RABBIT_USER`, `RABBIT_PASSWORD` | Choose a local RabbitMQ username (not `guest`) and password. |
| `CATALOG_ROOT_PASSWORD`, `CATALOG_DB_PASSWORD`, `LOAN_ROOT_PASSWORD`, `LOAN_DB_PASSWORD`, `RESERVATION_ROOT_PASSWORD`, `RESERVATION_DB_PASSWORD`, `USER_ROOT_PASSWORD`, `USER_DB_PASSWORD`, `NOTIFICATION_ROOT_PASSWORD`, `NOTIFICATION_DB_PASSWORD` | Choose passwords for the separate MySQL instances and application users. |
| `CATALOG_MONGO_USER`, `CATALOG_MONGO_PASSWORD` | Choose MongoDB credentials. |
| `NEO4J_PASSWORD` | Choose a Neo4j password of at least eight characters. |
| `KEYCLOAK_ADMIN_USERNAME`, `KEYCLOAK_ADMIN_PASSWORD` | Choose credentials for the Keycloak administration console. |
| `KEYCLOAK_BACKEND_CLIENT_ID` | Set to `userservice-backend`, matching the imported realm. |
| `KEYCLOAK_BACKEND_CLIENT_SECRET` | Choose a strong secret for the UserService confidential client. |
| `BREVO_API_KEY`, `BREVO_SENDER_EMAIL`, `BREVO_SENDER_NAME` | Required for real email delivery. Use a valid Brevo key and verified sender. |
| `GRAFANA_ADMIN_PASSWORD` | Choose a password for Grafana (Kubernetes). |
| `GOOGLE_CLIENT_ID`, `GOOGLE_CLIENT_SECRET` | Optional Google OAuth credentials; see authentication below. |

Use local development credentials only. Avoid characters that require escaping in connection strings or Compose interpolation, and do not commit `.env` files containing secrets. Review existing service-local `.env` and application settings files for credentials before sharing the repository publicly.

> **Email safety:** The root `docker-compose.yaml` and `compose.integration.yaml` currently set `Notification__DryRun: "false"`. For local testing without sending real emails, change it to `"true"` under `notification-worker.environment` in the Compose file you are using. The Kubernetes deployment already uses dry-run mode. Dry-run notifications are logged and recorded as processed; switching to live mode does not resend them automatically.

### 3. Start the entire system

```bash
docker compose up -d --build
docker compose ps -a
```

Compose builds the services and frontend, starts the databases, RabbitMQ, Keycloak and Ollama, applies Flyway migrations, initializes Catalog lookup data and the MongoDB and Neo4j schemas, and pulls `llama3.2`. UserService applies EF Core migrations on startup. Initialization containers exiting with code 0 is expected. The first run may take longer because of image and model downloads.

Once the frontend and backend are ready, open **<http://localhost:5173>**.

### 4. Local service URLs

| Service | Docker Compose URL |
| --- | --- |
| Frontend | <http://localhost:5173> |
| Catalog GraphQL | <http://localhost:18081/graphql> |
| Loan Swagger | <http://localhost:18082/swagger> |
| Reservation Swagger | <http://localhost:18083/swagger> |
| User Swagger | <http://localhost:18084/swagger> |
| Recommendation Swagger | <http://localhost:18085/swagger> |
| Keycloak / Admin console | <http://localhost:8081/admin/> |
| RabbitMQ Management | <http://localhost:15675> |
| Neo4j Browser | <http://localhost:17474> (Bolt: `localhost:17687`) |

Host MySQL ports: Catalog `3307`, Loan `3308`, Reservation `3309`, User `3310`, Notification `3311`. MongoDB and Ollama are internal to the Compose network. Notification has no HTTP API. RabbitMQ's AMQP port `5672` is internal in the main Compose setup.

### 5. Register a member and populate the catalog

The `Library` realm is imported automatically on a fresh Keycloak instance. Open the frontend, register a test member using fictional personal information and sign in. The frontend calls UserService to create or retrieve the library profile and refreshes the access token to obtain the `library_user_id` claim.

For administrative functionality, open the Keycloak administration console using the bootstrap credentials, select the **Library** realm, find the registered user, and assign the `admin` realm role under Role mapping. Sign out and back in to refresh the token. Ordinary members receive the `user` role by default.

The default Compose initialization loads reference data (languages, publishers, creators, genres and tags), not a complete catalog of books or physical copies. To try the main workflows:

1. Sign in as an administrator and create a book or board game in the catalog.
2. Allow the catalog event to reach the other services, then register a physical copy through the inventory administration screen.
3. Sign in as a member and borrow the item, or reserve it when no copy is available.
4. Return the loan and inspect reservation status, RabbitMQ events and notification logs. Create additional titles and borrowing history to demonstrate personalised recommendations.

Changes between services may take a moment to appear; refresh the relevant frontend view if needed.

### Authentication configuration

The realm uses the public `library-frontend` client with Authorization Code Flow and PKCE, the `library-api` audience, and the `library_user_id` mapper. The `userservice-backend` confidential client allows UserService to manage linked Keycloak attributes.

Google sign-in requires valid Google OAuth credentials. Configure the Google identity provider in the `Library` realm with your own client ID and secret if needed. The checked-in realm has a configured client ID and references `GOOGLE_CLIENT_SECRET`; setting `GOOGLE_CLIENT_ID` in `.env` alone does not update the imported realm. The Google OAuth redirect URI must match the environment:

- Compose: `http://localhost:8081/realms/Library/broker/google/endpoint`
- Kubernetes: `http://localhost:30086/realms/Library/broker/google/endpoint`

Existing Keycloak realms are not overwritten by startup imports. If claims or credentials have changed, update the existing realm in the administration console or recreate it in a disposable local environment.

### Useful Docker commands

```bash
docker compose ps -a                             # Status including initialization jobs
docker compose logs -f catalog-api                # Follow service logs
docker compose logs notification-worker           # Inspect notification processing
docker compose logs catalog-flyway ollama-init    # Inspect startup jobs
docker compose up -d --build catalog-api          # Rebuild/start one service and dependencies
docker compose up -d --build --no-deps loan-api    # Rebuild just Loan
docker compose restart reservation-api            # Restart a service
docker compose stop                               # Stop without removing containers
docker compose down                               # Remove containers, preserve named volumes
```

**Destructive reset:** `docker compose down -v` deletes named volumes, including databases, Keycloak accounts, RabbitMQ data and downloaded Ollama models. Only use it when you intentionally want a fresh development environment.

### Frontend development with hot reload

With the Compose backend running:

```bash
docker compose stop library-frontend
cd Frontend
npm ci
npm run dev:compose
```

Open <http://localhost:5173>. `npm run dev` instead uses the Kubernetes gateway configuration in `.env.development`. `npm run build` builds the frontend; `npm test` executes its tests. See [Frontend README](Frontend/README.md).

The root Compose file is the recommended integrated setup. The individual microservice directories also contain local Compose configurations for isolated service development; their ports and configuration may differ. `compose.integration.yaml` is a backend-only alternative that expects Ollama on the host (`host.docker.internal:11434`) for AI-assisted recommendations, rather than starting an Ollama container.

## Local Kubernetes deployment

This setup simulates a production-like environment with Kong, independently deployed workloads, persistent volumes, initialization Jobs, observability and autoscaling. It uses prebuilt, explicitly tagged Docker Hub images. It is not a hardened public production deployment.

Stop the Compose frontend and any Vite server before exposing the Kubernetes frontend. Ensure that your `kubectl` context targets the intended local cluster and that a default StorageClass is available.

### 1. Namespace and secrets

Reuse a populated root `.env` (see above). Kubernetes reads the values through a Secret named `library-secrets`. For this command, use plain `KEY=value` lines without shell quoting in `.env`.

```bash
kubectl config current-context
kubectl get nodes
kubectl get storageclass
kubectl apply -f kubernetes/00-namespace.yaml
kubectl create secret generic library-secrets -n library --from-env-file=.env
```

The Secret creation command is for a fresh installation. If it already exists and needs updating, use:

```bash
kubectl create secret generic library-secrets -n library --from-env-file=.env --dry-run=client -o yaml | kubectl apply -f -
```

For Google sign-in, the Keycloak deployment optionally reads a separate Secret called `library-google-oauth` with key `GOOGLE_CLIENT_SECRET`. Create it using a private env file containing that key only (`google-oauth.env` is an example filename; keep it outside version control):

```bash
kubectl create secret generic library-google-oauth -n library --from-env-file=google-oauth.env
```

Use the correct Google client ID in the realm configuration or configure it in the console. Restart affected deployments after changing environment-based secrets. Password changes also need to be applied to existing database/Keycloak accounts; updating a Secret alone does not change persisted credentials.

### 2. Deploy infrastructure

```bash
kubectl apply -f kubernetes/rabbitmq/ -f kubernetes/catalog-mysql/ -f kubernetes/catalog-mongodb/
kubectl apply -f kubernetes/loan-mysql/ -f kubernetes/reservation-mysql/ -f kubernetes/user-mysql/
kubectl apply -f kubernetes/notification-mysql/ -f kubernetes/recommendation-neo4j/
kubectl apply -f kubernetes/library-keycloak/ -f kubernetes/ollama/
kubectl get pods,pvc -n library
```

Wait for the databases, RabbitMQ and Keycloak to become ready before continuing. Use `kubectl rollout status deployment/<name> -n library --timeout=300s` for an individual deployment.

### 3. Initialize databases and the AI model

```bash
kubectl apply -f kubernetes/catalog-flyway/ -f kubernetes/loan-flyway/ -f kubernetes/reservation-flyway/ -f kubernetes/notification-flyway/
kubectl wait -n library --for=condition=complete job/catalog-flyway job/loan-flyway job/reservation-flyway job/notification-flyway --timeout=600s
kubectl apply -f kubernetes/catalog-lookups/ -f kubernetes/catalog-mongo-setup/ -f kubernetes/recommendation-neo4j-schema/
kubectl apply -f kubernetes/ollama-model-setup/
kubectl wait -n library --for=condition=complete job/catalog-lookups job/catalog-mongo-setup job/recommendation-neo4j-schema --timeout=600s
kubectl wait -n library --for=condition=complete job/ollama-model-setup --timeout=1800s
```

Kubernetes uses `llama3.2:1b`. UserService runs its own EF Core migrations at startup. Verify successful Jobs with `kubectl get jobs -n library`; inspect failures with `kubectl logs -n library job/<name>`. Completed Jobs do not rerun simply because you apply the same manifest again. For a deliberate migration update, synchronize the SQL ConfigMap with the service's migration files and recreate the corresponding Job.

### 4. Install monitoring and autoscaling dependencies

```bash
kubectl apply -f kubernetes/metrics-server/components.yaml
kubectl apply --server-side -f kubernetes/keda/keda-2.21.0.yaml
kubectl wait --for=condition=Established crd/scaledobjects.keda.sh --timeout=180s
kubectl rollout status -n keda deployment/keda-operator --timeout=300s
kubectl rollout status -n keda deployment/keda-admission --timeout=300s
kubectl rollout status -n keda deployment/keda-metrics-apiserver --timeout=300s
kubectl apply -f kubernetes/observability/
```

Install these cluster-wide components only on a cluster intended for this project. If they are already installed, verify compatibility rather than blindly replacing them.

### 5. Deploy the microservices, gateway and frontend

```bash
kubectl apply -f kubernetes/catalog-api/ -f kubernetes/catalog-outbox-worker/
kubectl apply -f kubernetes/loan-api/ -f kubernetes/reservation-api/ -f kubernetes/user-api/
kubectl apply -f kubernetes/recommendation-api/ -f kubernetes/notification-worker/
kubectl apply -f kubernetes/api-gateway/ -f kubernetes/frontend/
kubectl get pods,svc,hpa -n library
kubectl rollout status deployment/library-frontend -n library --timeout=300s
kubectl port-forward -n library svc/library-frontend 5173:80
```

Keep the port-forward terminal open and use <http://localhost:5173>. Register a member and create catalog data as described in the Compose setup. The two environments have separate persisted data.

| Component | Kubernetes access |
| --- | --- |
| Frontend | <http://localhost:5173> (port-forward) |
| Kong API Gateway | <http://localhost:30080> |
| Catalog GraphQL through Kong | <http://localhost:30080/graphql> |
| Keycloak | <http://localhost:30086/admin/> |
| RabbitMQ Management | <http://localhost:30087> |
| Neo4j Browser | <http://localhost:30088> (Bolt: `localhost:30089`) |
| Grafana | <http://localhost:3000> (port-forward below) |
| Prometheus | <http://localhost:9090> (port-forward below) |

The NodePort addresses assume Docker Desktop or a cluster exposing NodePorts on localhost. Other Kubernetes distributions may require additional networking configuration.

Swagger is not routed by Kong. To access a REST API's Swagger UI directly, port-forward its service (for example `kubectl port-forward -n library svc/loan-api 18082:8080`) and open `/swagger` on the forwarded port.

### Useful Kubernetes commands

```bash
kubectl get pods,svc,deploy,job,pvc -n library
kubectl logs -n library deployment/catalog-outbox-worker -f
kubectl logs -n library deployment/notification-worker -f
kubectl describe pod -n library <pod-name>
kubectl get events -n library --sort-by=.lastTimestamp
kubectl rollout restart deployment/loan-api -n library
kubectl rollout status deployment/loan-api -n library
kubectl get scaledobjects,hpa -n library
kubectl top pods -n library
```

To release a new version, update the image tag in the corresponding deployment manifest, apply it using `kubectl apply -f <manifest>`, and check rollout status. Update both the Catalog API and outbox worker image tags when releasing Catalog. Rollbacks can be performed by restoring the previous tag; ensure database changes remain compatible.

To remove the local application environment, `kubectl delete namespace library` deletes the namespace's resources, including PVCs and potentially their persisted data. Cluster-wide KEDA, Metrics Server and observability RBAC resources are not removed by this command.

## Monitoring, logging and autoscaling

Run the following port-forwards in separate terminals:

```bash
kubectl port-forward -n library svc/grafana 3000:3000
kubectl port-forward -n library svc/prometheus 9090:9090
```

Log into Grafana as `admin` using `GRAFANA_ADMIN_PASSWORD`. Prometheus collects metrics from RabbitMQ, Kong, Kubernetes and KEDA. Loki receives selected pod logs through Grafana Alloy (Catalog API, Catalog outbox worker and Kong). Use Grafana Explore with the provisioned Prometheus and Loki data sources.

| Deployment | Scaling trigger | Replicas |
| --- | --- | --- |
| Catalog API | CPU utilization target: 65% | 1–4 |
| Recommendation API | `recommendation.catalog` queue: 10 ready messages per replica | 1–4 |

Both use a 120-second scale-down stabilization window. The separate Catalog outbox worker remains a single replica.

The [scripts](scripts/) directory contains:

- `k6 run scripts/catalog-load.js` — generates GraphQL traffic against Kong (requires k6). Set `CATALOG_URL` to target a different endpoint. Kong rate limiting may affect results.
- `python scripts/recommendation-load.py` — publishes synthetic catalog events to RabbitMQ for scaling experiments. Before running, create a topic exchange `recommendation.scaling-test` and bind it to the existing `recommendation.catalog` queue with `catalog.item.*` (or `catalog.item.added`) in RabbitMQ Management. Use a disposable environment; the script adds synthetic item data to Recommendation's graph.
- `python scripts/configure-keycloak-claims.py` — updates the source realm and regenerates its Kubernetes ConfigMap. It does not update a running Keycloak realm.

## APIs and event communication

REST APIs use `/api/v1/`; GraphQL evolves through its schema rather than URL versioning. The service documentation linked above provides additional endpoint and implementation details.

| API | Main paths |
| --- | --- |
| Catalog | `/graphql` (`itemsPage`, `itemById`, administrative mutations) |
| Loan | `/api/v1/loans`, `/api/v1/inventory`, `/api/v1/fines`, `/api/v1/catalogitems` |
| Reservation | `/api/v1/reservations`, `/api/v1/items`, `/api/v1/inventory` (gateway projection route: `/api/v1/reservation/inventory`) |
| User | `/api/v1/auth/me`, `/api/v1/auth/profile`, `/api/v1/users` |
| Recommendation | `/api/v1/recommendations/{loanerId}` |

Use Swagger for REST documentation and the live GraphQL schema at `/graphql?sdl`. For example, from the Compose environment:

```bash
curl --fail 'http://localhost:18081/graphql?sdl' -o Catalog/schema.graphql
```

Protected requests require `Authorization: Bearer <access-token>`; administrative actions require the `admin` realm role. Browsing the catalog and reading Loan inventory are public.

### RabbitMQ event overview

Exchanges are topic exchanges. Routing keys are case-sensitive.

| Exchange | Events / routing keys | Consumers |
| --- | --- | --- |
| `catalog.events` | `catalog.item.added`, `catalog.item.updated`, `catalog.item.deleted` | Loan, Reservation, Recommendation |
| `user.events` | `user.created`, `user.email.updated` | Notification (both), Recommendation (`user.created`) |
| `loan.events` | `Loan.Created`, `Loan.Returned`, `Loan.Overdue` | Recommendation (`Loan.Created`), Notification (returned/overdue) |
| `loan.events` | `Inventory.Created`, `Inventory.Updated`, `Inventory.Deleted` | Reservation |
| `loan.events` | `Fine.Created`, `Fine.Paid`, `Fine.Overdue` | Notification |
| `reservation.events` | `reservation.created`, `reservation.ready`, `reservation.cancelled` | Notification |

Main consumer queues: `loan.catalog.items`, `reservation.catalog.items`, `reservation.loan.inventory`, `recommendation.catalog`, `recommendation.user`, `recommendation.loan` and `notification.messages`. Recommendation and Notification have dead-letter queues (`recommendation.dead` and `notification.dead`). Message payload definitions are in the services' messaging/contract source files and their READMEs.

## Testing

Install the required .NET SDKs/runtimes and start Docker before running the test projects. The full solution contains tests with different infrastructure requirements, so running projects separately is recommended.

### Unit, API integration and security tests

From the repository root:

```bash
dotnet test Catalog.Tests/Catalog.Tests.csproj
dotnet test LoanUnitTests/LoanUnitTests.csproj
dotnet test ReservationAPIMicroserviceTests/ReservationAPIMicroserviceTests.csproj
dotnet test User.UnitTests/UserService.UnitTests.csproj
dotnet test UserService.SecurityTests/UserService.SecurityTests.csproj
dotnet test Recommendation.UnitTest/Recommendation.UnitTest.csproj
```

Reservation tests include RabbitMQ Testcontainers and API tests using `WebApplicationFactory`. Notification currently has build validation but no dedicated automated test project.

### Recommendation integration tests

These tests connect to dedicated RabbitMQ and Neo4j containers on host ports 5672 and 7687. Do not point them at an existing database; they clear graph data during tests.

```bash
docker compose -f Recommendation.IntegrationTests/docker-compose.test.yml up -d --wait
docker compose -f Recommendation.IntegrationTests/docker-compose.test.yml exec -T neo4j-test cypher-shell -u neo4j -p testpassword < Recommendation/Database/schema.cypher
dotnet test Recommendation.IntegrationTests/Recommendation.IntegrationTests.csproj
docker compose -f Recommendation.IntegrationTests/docker-compose.test.yml down -v
```

The credentials above are the fixed test-only credentials in the test Compose file. The input redirection command uses Bash/Git Bash.

### Loan and Reservation cooperation tests

These tests run actual Loan and Reservation APIs with their MySQL databases, RabbitMQ and an isolated Keycloak test realm. They verify inventory synchronization when loans are created/returned and rejection of unauthenticated requests. Stop the regular Compose environment first to avoid port conflicts.

Create `LoanReservationSystemTest/system-test.env` with the following keys, replacing placeholders with test-only values:

```dotenv
RABBIT_USER=systemtest
RABBIT_PASSWORD=<password>
LOAN_ROOT_PASSWORD=<password>
LOAN_DB_PASSWORD=<password>
RESERVATION_ROOT_PASSWORD=<password>
RESERVATION_DB_PASSWORD=<password>
SYSTEM_TEST_CLIENT_SECRET=<random-test-secret>
```

```bash
docker compose -f compose.integration.yaml -f compose.system-auth.yaml --env-file LoanReservationSystemTest/system-test.env -p loan-reservation-systemtest up -d --build system-test-keycloak loan-api reservation-api
dotnet test LoanReservationSystemTest/LoanReservationSystemTest.csproj
docker compose -f compose.integration.yaml -f compose.system-auth.yaml --env-file LoanReservationSystemTest/system-test.env -p loan-reservation-systemtest down -v
```

See the [system test README](LoanReservationSystemTest/README.md). Compose may warn about unset variables for unrelated services in the integration file; the selected test services only need the values above.

### Frontend tests

```bash
cd Frontend
npm ci
npm test
npm run build
```

## CI/CD and versioning

GitHub Actions workflows in [`.github/workflows/`](.github/workflows/) validate individual services and the frontend. On pushes to `main`, the service-specific CI/CD workflows run their CI checks and publish Docker images to Docker Hub with `latest` and commit-based tags when those checks succeed. Loan and Reservation additionally require the cooperation test workflow (`system-ci.yml`). Kubernetes deployment is manual (Continuous Delivery).

The image publishing workflows require the repository variable `DOCKERHUB_USERNAME` and secret `DOCKERHUB_TOKEN`. Static analysis uses `SONAR_TOKEN` in `build.yml`; in this repository snapshot that workflow is configured for pushes to `master` and manual dispatch, not `main`. Sonar analysis is not a publication gate in the service CI/CD workflows.

Database migrations are versioned with Flyway for Catalog, Loan, Reservation and Notification, and EF Core migrations for UserService. Neo4j schema and MongoDB initialization scripts are tracked in the repository. Source changes are managed through Git and feature branches/pull requests.

## Troubleshooting

| Issue | What to check |
| --- | --- |
| Frontend cannot connect | Verify port 5173 is free and the frontend uses the correct Compose or gateway mode. Check backend containers and Keycloak. |
| Catalog is empty | The initial lookup seed does not create items. Add items using an admin account and allow the outbox to update MongoDB. |
| A new item is missing from inventory or another service | Check RabbitMQ queues and Catalog outbox/consumer logs; allow asynchronous propagation. Start consumers before publishing test data. |
| Login works but API returns 401/403 | Check the correct realm, token issuer/audience, realm roles and `library_user_id` mapper; sign out and back in. Verify the backend client secret and profile provisioning. |
| Google login fails | Check the Google identity provider credentials and redirect URI in the selected realm. |
| Notifications fail | Check the Brevo configuration, recipient data, dry-run setting and `notification.dead` queue. |
| Recommendations are slow or unavailable | Check Neo4j, the Ollama model and recommendation logs. The service can fall back to graph ranking if Ollama is unavailable. |
| Kubernetes pods are Pending / CrashLoopBackOff | Check resource capacity, PVCs, Secrets, initialization Jobs, image tags, and pod events/logs. |

## Current scope and limitations

This is an educational MVP. Transactional outbox is implemented in Catalog and User but not in Loan and Reservation. A full compensating Saga workflow is not implemented. Notification is currently a continuously running event-driven worker in the local deployments, not a deployed cloud function. Centralized logging and automated test coverage are partial, and there is no automated full frontend-to-backend end-to-end suite. Autoscaling is demonstrated for selected application workloads rather than for the databases.

A future Azure-based deployment is described in the project report; the repository provides Docker Compose and local Kubernetes configurations, not a live cloud deployment. For detailed design decisions, service responsibilities, diagrams and trade-offs, refer to the project report and individual service READMEs.
