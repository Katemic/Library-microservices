
# UserService

UserService manages library members and their profiles. Authentication is handled by Keycloak, while user data is stored in MySQL.

## Features

- Create, retrieve and update user profiles.
- Manage and deactivate users as an administrator.
- Authenticate and authorize requests using JWT and roles.
- Publish user events to RabbitMQ using the Transactional Outbox pattern.

## Technologies

- ASP.NET Core (.NET 10)
- Entity Framework Core and MySQL
- Keycloak (OAuth 2.0 / OpenID Connect)
- RabbitMQ
- Docker and Kubernetes
- MSTest and GitHub Actions

## API Endpoints

| Method | Endpoint | Description |
| --- | --- | --- |
| GET | `/api/v1/auth/me` | Get current identity |
| POST | `/api/v1/auth/profile` | Initialize user profile |
| GET | `/api/v1/users` | Get all users (admin) |
| GET | `/api/v1/users/{id}` | Get user by ID (admin) |
| PUT | `/api/v1/users/{id}` | Update user (admin) |
| PUT | `/api/v1/users/me` | Update own profile |
| DELETE | `/api/v1/users/{id}` | Deactivate user (admin) |

All endpoints require a valid access token and the appropriate permissions.

## Getting Started

Make sure Docker Desktop is running and the shared `.env` file is configured. From the repository root, run:

```bash
docker compose --env-file .env -f UserService/docker-compose.yml up -d --build
```

Swagger: http://localhost:18084/swagger

To run UserService as part of the complete library system, use the repository-level Docker Compose or Kubernetes setup instead.

## Testing

UserService includes 21 automated tests using MSTest, covering:

- User management and business logic.
- Keycloak user provisioning, idempotency and mapping conflicts.
- JWT authentication and role-based authorization.

Run from the repository root:

```bash
dotnet test User.UnitTests/UserService.UnitTests.csproj
dotnet test UserService.SecurityTests/UserService.SecurityTests.csproj
```

## CI/CD

GitHub Actions builds the service and runs the automated tests. On pushes to `main`, the Docker image is published to Docker Hub if the CI workflow succeeds.
