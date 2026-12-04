# 📚 Reservation Microservice

A dedicated, event-driven microservice for managing library reservations.

The Reservation Microservice maintains reservation data independently while synchronizing catalog and inventory information through RabbitMQ.

**Technologies:** .NET · ASP.NET Core · MySQL · RabbitMQ · Docker

---

## 📑 Table of Contents

- [🎯 Overview](#-overview)
- [✨ Key Features](#-key-features)
- [🏗️ Architecture](#architecture)
- [🎯 Responsibilities](#-responsibilities)
- [🌐 API Endpoints](#-api-endpoints)
- [📖 Swagger – API Documentation](#-swagger--api-documentation)
- [🗄️ Data & Database](#data-database)
- [🐳 Docker Setup](#-docker-setup)
- [📨 RabbitMQ Integration](#-rabbitmq-integration)
- [⚙️ Configuration](#️-configuration)
- [🚀 Quick Start](#-quick-start)
---

## 🎯 Overview

The Reservation Microservice is responsible for handling reservations within the Library Management System.

It provides a dedicated REST API for creating, retrieving, and cancelling reservations. In addition, it maintains local representations of catalog items and physical inventory, allowing it to access relevant information without constantly requesting data from other microservices.

Communication between services is handled asynchronously through RabbitMQ, using an event-driven architecture.

## ✨ Key Features

| Feature | Description |
|---|---|
| 📖 Reservation Management | Create, retrieve, and cancel library reservations. |
| 📚 Catalog Synchronization | Maintains local item information through Catalog events. |
| 📦 Inventory Synchronization | Maintains local inventory information through Loan events. |
| 📨 Event Publishing | Publishes reservation-related events to RabbitMQ. |
| 🗄️ Independent Data Ownership | Owns and manages its reservation database. |
| 🐳 Docker Support | Runs as part of the shared Library System environment. |

---
<a id="architecture"></a>
## 🏗️ Architecture

The Reservation Microservice is part of a larger distributed Library Management System.

Each microservice owns its own data and is responsible for its own business logic. Services communicate through REST APIs and asynchronous messages.

### 🧩 Position in the Library System

| Microservice | Responsibility | Relationship |
|---|---|---|
| 📚 Catalog | Manages library items and catalog information. | Sends item events. |
| 📦 Loan | Manages loans and physical inventory. | Sends inventory events. |
| 📅 Reservation | Manages library reservations. | This service. |
| 👤 User | Manages users and authentication. | Part of the wider system. |
| 🔔 Notification | Handles notifications and emails. | Can react to system events. |
| 💡 Recommendation | Provides recommendations. | Part of the wider system. |

### 🔄 Communication Overview

The Reservation Microservice has two primary communication responsibilities.

**📥 Incoming Communication**

- Catalog publishes item events.
- Loan publishes inventory events.
- Reservation consumes these events and updates its local database.

**📤 Outgoing Communication**

- Reservation publishes reservation-related events.
- Other microservices can subscribe to these events and react accordingly.

### Architecture Diagram

```text
                  LIBRARY MANAGEMENT SYSTEM

       ┌─────────────────┐
       │     CATALOG     │
       │   MICROSERVICE  │
       └────────┬────────┘
                │
          catalog.events
                │
                ▼
       ┌─────────────────┐
       │    RABBITMQ     │
       │  MESSAGE BROKER │
       └────────┬────────┘
                │
                ▼
       ┌─────────────────────────────┐
       │                             │
       │     RESERVATION SERVICE     │
       │                             │
       │  ┌───────────────────────┐  │
       │  │       REST API        │  │
       │  └───────────────────────┘  │
       │                             │
       │  ┌───────────────────────┐  │
       │  │   Catalog Consumer    │  │
       │  └───────────────────────┘  │
       │                             │
       │  ┌───────────────────────┐  │
       │  │  Inventory Consumer   │  │
       │  └───────────────────────┘  │
       │                             │
       │  ┌───────────────────────┐  │
       │  │    Event Publisher    │  │
       │  └───────────────────────┘  │
       │                             │
       └──────────────┬──────────────┘
                      │
                      ▼
             ┌─────────────────┐
             │ RESERVATION DB  │
             │      MySQL      │
             └─────────────────┘
                      ▲
                      │
                loan.events
                      │
             ┌────────┴────────┐
             │                │
       ┌─────┴────────┐  ┌─────┴────────┐
       │     LOAN     │  │   RABBITMQ   │
       │ MICROSERVICE │  │              │
       └──────────────┘  └──────────────┘
```
---

## 🎯 Responsibilities

The Reservation Microservice is responsible for:

- Managing its own reservation data.
- Providing REST endpoints for reservation operations.
- Maintaining local copies of Catalog items.
- Maintaining local copies of Loan inventory.
- Consuming events from other microservices.
- Publishing reservation events for other services.
- Maintaining consistency through asynchronous synchronization.

> **Data ownership principle:** Reservation owns its reservation data. Catalog and Loan remain the authoritative owners of their respective information.

---

## 🌐 API Endpoints

The Reservation Microservice exposes REST endpoints for managing reservations and accessing locally synchronized data.

### 🚀 Base URL

```http
http://localhost:18083
```

### 📅 Reservations

**API Version:** `v1`

**Base route:** `/api/v1/Reservations`

| Method | Endpoint | Description |
|---|---|---|
| `GET` | `/api/v1/Reservations` | Retrieve all reservations. |
| `GET` | `/api/v1/Reservations/{id}` | Retrieve a reservation by ID. |
| `POST` | `/api/v1/Reservations` | Create a reservation. |
| `DELETE` | `/api/v1/Reservations/{id}` | Cancel/delete a reservation. |

#### 📖 Retrieve All Reservations

```http
GET /api/v1/Reservations
```

Returns all reservations stored in the Reservation database.

**Responses:**

- `200 OK` – Reservations retrieved successfully.
- `404 Not Found` – No reservations found.

#### 🔍 Retrieve Reservation by ID

```http
GET /api/v1/Reservations/5
```

Returns a specific reservation based on its ID.

**Responses:**

- `200 OK` – Reservation found.
- `404 Not Found` – Reservation does not exist.

#### ➕ Create Reservation

```http
POST /api/v1/Reservations
Content-Type: application/json
```

Creates a new reservation using `ReservationCreateDto`.

The exact request structure is defined by the DTO in the application.

**Responses:**

- `201 Created` – Reservation successfully created.
- `400 Bad Request` – User already has a reservation.
- `404 Not Found` – A referenced entity does not exist.

#### ❌ Cancel Reservation

```http
DELETE /api/v1/Reservations/5
```

Deletes an existing reservation.

**Responses:**

- `200 OK` – Reservation successfully deleted.
- `404 Not Found` – Reservation does not exist.

### 📚 Items

Items are locally synchronized from the Catalog Microservice.

**Base route:** `/api/items`

| Method | Endpoint | Description |
|---|---|---|
| `GET` | `/api/items` | Retrieve all non-deleted items. |
| `GET` | `/api/items/{id}` | Retrieve an item by ID. |

#### Retrieve All Items

```http
GET /api/items
```

Returns all locally stored items that have not been marked as deleted.

**Example response:**

```json
[
  {
    "id": 1,
    "name": "The Hobbit"
  },
  {
    "id": 2,
    "name": "1984"
  }
]
```

#### Retrieve Item by ID

```http
GET /api/items/1
```

Returns an individual item.

**Responses:**

- `200 OK` – Item found.
- `404 Not Found` – Item does not exist or has been deleted.

### 📦 Inventory

Inventory is locally synchronized from the Loan Microservice.

**Base route:** `/api/inventory`

| Method | Endpoint | Description |
|---|---|---|
| `GET` | `/api/inventory` | Retrieve all inventory records. |
| `GET` | `/api/inventory/{id}` | Retrieve inventory by ID. |

#### Retrieve All Inventory

```http
GET /api/inventory
```

Returns locally stored inventory records, including their associated item information.

**Example response:**

```json
[
  {
    "id": 1,
    "status": "AVAILABLE",
    "barcode": "LIB-0001",
    "placement": "A1-S2",
    "item": 1,
    "itemName": "The Hobbit"
  }
]
```

#### Retrieve Inventory by ID

```http
GET /api/inventory/1
```

Returns an individual inventory record.

**Responses:**

- `200 OK` – Inventory record found.
- `404 Not Found` – Inventory record does not exist.
---

## 📖 Swagger – API Documentation

The Reservation Microservice provides interactive API documentation through Swagger UI.

Swagger allows developers to explore available endpoints, inspect request and response schemas, and execute API requests directly from the browser.

### Access Swagger UI

Once the service is running, open:
```http
http://localhost:18083/swagger
```

### Available Features

- Explore all available REST API endpoints.
- Inspect request and response models.
- View HTTP status codes and API parameters.
- Execute API requests directly through Swagger UI.

> **Note:** Swagger availability depends on the application's environment and configuration.
---
<a id="data-database"></a>
## 🗄️ Data & Database
The Reservation Microservice owns its own MySQL database.

### Database Overview

| Property | Configuration |
|---|---|
| Database | `ReservationDb` |
| Database Engine | MySQL 8.4 |
| Host Port | `3309` |
| Docker Port | `3306` |
| ORM | Entity Framework Core |
| Migration Tool | Flyway |

### 🏠 Data Ownership

The Reservation database contains both its own business data and local representations of information owned by other services.

| Data | Original Owner | Purpose |
|---|---|---|
| 📅 Reservations | Reservation | Core business data. |
| 📚 Items | Catalog | Local item information. |
| 📦 Inventory | Loan | Local physical inventory information. |

> **Important:** Local copies of Catalog and Loan data do not transfer ownership. Those services remain the source of truth.

### 🔄 Data Synchronization

Data is synchronized asynchronously through RabbitMQ.

#### 📚 Catalog Items

The Catalog consumer listens for the following events:

| Event | Action |
|---|---|
| `catalog.item.added` | Creates a local item. |
| `catalog.item.updated` | Updates an existing item. |
| `catalog.item.deleted` | Marks an item as deleted. |

Synchronization includes:

- Event schema validation.
- Event ID validation.
- Item version validation.
- Duplicate event protection.
- Outdated event protection.
- Soft deletion of catalog items.

Item versions ensure that older events do not overwrite newer information.

#### 📦 Inventory

The Inventory consumer listens for:

| Event | Action |
|---|---|
| `Inventory.Created` | Creates a local inventory record. |
| `Inventory.Updated` | Updates an existing inventory record. |
| `Inventory.Deleted` | Removes the local inventory record. |

**Inventory status mapping:**

| Loan Status | Reservation Status |
|---|---|
| Available | `AVAILABLE` |
| Loaned | `UNAVAILABLE` |
| Unavailable | `UNAVAILABLE` |

If an inventory event arrives before its corresponding Catalog item has been synchronized, the message is requeued for processing later.

### 🛠️ Database Migrations

Flyway handles database schema creation and updates.

Migration files are located in:

```text
ReservationAPIMicroservice/
└── database/
    └── Migrations/
```

Migrations execute automatically during Docker Compose startup.

The Reservation API starts only after the migration container completes successfully.

 ---

## 🐳 Docker Setup

The Reservation Microservice runs inside the shared Docker Compose environment used by the Library Management System.

### 📦 Docker Services

| Service | Purpose | Host Port |
|---|---|---|
| `reservation-api` | REST API | `18083` |
| `reservation-mysql` | MySQL database | `3309` |
| `reservation-flyway` | Database migrations | Internal |
| `rabbitmq` | Shared message broker | `15675` (UI) |

### 📋 Prerequisites

Before starting the service, make sure you have:

- Docker Desktop or Docker Engine.
- Docker Compose v2.
- Git (if cloning the repository).

### 1️⃣ Environment Variables

Create a `.env` file in the same directory as your Docker Compose file.

The Reservation Microservice requires:

    # RabbitMQ
    RABBIT_USER=guest
    RABBIT_PASSWORD=your_rabbit_password

    # Reservation MySQL
    RESERVATION_ROOT_PASSWORD=your_root_password
    RESERVATION_DB_PASSWORD=your_reservation_password

The shared Docker Compose file also references environment variables for the other microservices. These must be configured when starting the entire system.

> 🔒 **Security:** Never commit real passwords, API keys, or production credentials to GitHub. Keep your `.env` file out of version control.

### 2️⃣ Start Reservation Microservice

Run the following command from the directory containing `docker-compose.yml`:

    docker compose up -d --build reservation-api

Docker Compose automatically starts the required dependencies:

- RabbitMQ.
- Reservation MySQL.
- Reservation Flyway.
- Reservation API.

The API waits for RabbitMQ to become healthy and for database migrations to finish successfully.

### 3️⃣ Start the Entire Library System

To start all microservices and infrastructure:

    docker compose up -d --build

### 4️⃣ Check Running Containers

    docker compose ps

### 5️⃣ View Logs

**Reservation API**

    docker compose logs -f reservation-api

**Database migrations**

    docker compose logs reservation-flyway

**RabbitMQ**

    docker compose logs -f rabbitmq

### 6️⃣ Stop the Services

Stop the containers:

    docker compose down

This removes the containers but preserves named Docker volumes.

To also remove persisted database and RabbitMQ data:

    docker compose down -v

> ⚠️ **Warning:** The `-v` option deletes the named volumes, including stored database and RabbitMQ data.

### 🌍 Access the Services

Once the containers are running, the following services are available:

| Service | Address |
|---|---|
| 📅 Reservation API | `http://localhost:18083` |
| 📨 RabbitMQ Management | `http://localhost:15675` |
| 🗄️ Reservation MySQL | `localhost:3309` |

The RabbitMQ Management UI allows you to inspect:

- Exchanges.
- Queues.
- Bindings.
- Published messages.
- Consumed messages.

Log in using the credentials defined in your `.env` file.

---

## 📨 RabbitMQ Integration

RabbitMQ is responsible for asynchronous communication between the Reservation Microservice and other services.

The Reservation Microservice acts as both a consumer and a publisher.

### 📥 Incoming Events – Consumers

#### 📚 Catalog Consumer

The Catalog consumer listens for item-related events.

**Configuration:**

| Property | Value |
|---|---|
| Exchange | `catalog.events` |
| Exchange Type | Topic |
| Queue | `reservation.catalog.items` |
| Binding Key | `catalog.item.*` |

**Supported routing keys:**

    catalog.item.added
    catalog.item.updated
    catalog.item.deleted

**Processing workflow:**

1. The message is deserialized.
2. The event structure and version are validated.
3. The local item is retrieved or created.
4. Newer item versions update the local database.
5. The message is acknowledged after successful processing.

Invalid messages are rejected without requeueing.

Temporary processing failures result in a retry through message requeueing.

#### 📦 Loan Inventory Consumer

The Inventory consumer listens for inventory-related events.

**Configuration:**

| Property | Value |
|---|---|
| Exchange | `loan.events` |
| Exchange Type | Topic |
| Queue | `reservation.loan.inventory` |
| Binding Key | `Inventory.*` |

**Supported routing keys:**

    Inventory.Created
    Inventory.Updated
    Inventory.Deleted

**Processing workflow:**

1. The message is deserialized.
2. Inventory identifiers and data are validated.
3. Loan inventory statuses are mapped to Reservation statuses.
4. The local inventory record is created, updated, or deleted.
5. The message is acknowledged after successful processing.

If the referenced Catalog item has not arrived yet, the event is requeued.

#### 🛡️ Consumer Reliability

Both consumers implement:

- Manual acknowledgements.
- Durable queues.
- Durable topic exchanges.
- Prefetch count of one.
- JSON validation.
- Rejection of invalid messages.
- Requeueing after processing failures.

This prevents messages from being acknowledged before their database operations succeed.

### 📤 Outgoing Events – Publisher

#### Reservation Publisher

The Reservation publisher distributes reservation-related events to RabbitMQ.

**Configuration:**

| Property | Value |
|---|---|
| Exchange | `reservation.events` |
| Exchange Type | Topic |
| Queue | `reservation.events.queue` |
| Binding Key | `reservation.*` |

**Supported routing keys:**

| Routing Key | Meaning |
|---|---|
| `reservation.created` | A reservation has been created. |
| `reservation.ready` | A reservation is ready. |
| `reservation.cancelled` | A reservation has been cancelled. |

#### Publishing Process

The publisher:

1. Receives a routing key and message.
2. Serializes the message into JSON.
3. Declares the durable topic exchange.
4. Declares the durable reservation event queue.
5. Binds the queue using `reservation.*`.
6. Publishes the message as persistent.

Messages are published with:

    Content-Type: application/json
    Delivery Mode: Persistent
    Exchange: reservation.events

The publisher uses `mandatory: true` when publishing.

> **Implementation note:** The publisher supports the routing keys above. Actual publication depends on the reservation business logic invoking the publisher.

### 🔀 RabbitMQ Communication Diagram

    CATALOG SERVICE                  LOAN SERVICE
           │                              │
           ▼                              ▼
    catalog.events                  loan.events
           │                              │
           ▼                              ▼
    reservation.catalog.items    reservation.loan.inventory
           │                              │
           └──────────────┬───────────────┘
                          │
                          ▼
                ┌─────────────────────┐
                │                     │
                │ RESERVATION SERVICE │
                │                     │
                │  Catalog Consumer   │
                │  Inventory Consumer │
                │  Event Publisher    │
                │                     │
                └──────────┬──────────┘
                           │
                           ▼
                  reservation.events
                           │
                ┌──────────┴──────────┐
                │                     │
                ▼                     ▼
         reservation.*         Other services
                                can subscribe

### 📊 Event Summary

| Direction | Exchange | Routing Pattern |
|---|---|---|
| 📥 Incoming | `catalog.events` | `catalog.item.*` |
| 📥 Incoming | `loan.events` | `Inventory.*` |
| 📤 Outgoing | `reservation.events` | `reservation.*` |

---

## ⚙️ Configuration

The Reservation Microservice receives its configuration through environment variables.

### Application Settings

| Setting | Description |
|---|---|
| `ASPNETCORE_ENVIRONMENT` | ASP.NET Core environment. |
| `ASPNETCORE_HTTP_PORTS` | Internal API port. |
| `ConnectionStrings__DefaultConnection` | Reservation MySQL connection string. |
| `RabbitMQ__Host` | RabbitMQ hostname. |
| `RabbitMQ__Port` | RabbitMQ port. |
| `RabbitMQ__User` | RabbitMQ username. |
| `RabbitMQ__Password` | RabbitMQ password. |

### 🐳 Internal Docker Networking

Within Docker Compose, services communicate using their Docker service names.

| Dependency | Internal Address |
|---|---|
| Reservation MySQL | `reservation-mysql:3306` |
| RabbitMQ | `rabbitmq:5672` |

**Important distinction:**

- `localhost:18083` is used when accessing the API from your host machine.
- `reservation-mysql:3306` is used when the API connects to MySQL inside Docker.
- `rabbitmq:5672` is used for internal RabbitMQ communication.

---

## 🚀 Quick Start

Want to get the Reservation Microservice running quickly?

### 1. Start the Service

    docker compose up -d --build reservation-api

### 2. Check Containers

    docker compose ps

### 3. View API Logs

    docker compose logs -f reservation-api

### 4. Stop the Service

    docker compose down

---

## 📚 Library Management System

**Reservation Microservice**

Independent data ownership. Asynchronous communication. Centralized reservation management.

Built with .NET · Powered by RabbitMQ 