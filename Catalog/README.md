
# Catalog Microservice

## Responsibilities

Catalog owns the library's book and board-game information,
including metadata, creators, publishers, languages, genres
and tags.

## Architecture

Catalog implements CQRS using:

- MySQL as its authoritative write database.
- MongoDB as its Catalog item read database.
- RabbitMQ for asynchronous communication.
- The Outbox pattern for reliable event publication.
- Snapshot and Tombstone patterns for distributing item state.

## GraphQL API

Kubernetes API Gateway:

    http://localhost:30080/graphql

Docker Compose:

    http://localhost:18081/graphql

The generated GraphQL schema is available in `schema.graphql`.

## Queries

| Operation | Authorization |
|---|---|
| ping | Public |
| items | Public, deprecated |
| itemsPage | Public |
| itemById | Public |
| catalogLookups | AdminOnly |

## Mutations

| Operation | Authorization |
|---|---|
| addBook | AdminOnly |
| addItem | AdminOnly |
| updateItem | AdminOnly |
| deleteItem | AdminOnly |

## Versioning

The GraphQL API uses continuous schema evolution rather than
URL-based API versioning.

New functionality is introduced through additive schema changes.
Legacy operations remain available during migration and are
marked with GraphQL deprecation directives when appropriate.

The original items query is deprecated in favor of itemsPage,
which supports ID-based cursor pagination.

Breaking schema changes require coordination with API consumers.

## Authentication

Catalog validates Keycloak access tokens using the library-api
audience.

Public queries do not require authentication.
Mutations and administrative reference queries require the
admin realm role.

## Generate the GraphQL schema

    curl.exe --fail "http://localhost:30080/graphql?sdl" -o Catalog/schema.graphql
