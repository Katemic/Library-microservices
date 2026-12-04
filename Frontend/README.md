# Chapter & Co. — Library Frontend

## Overview

The frontend is a React application within the Library-microservices monorepo. It is developed using VS Code, while the backend microservices are developed using Visual Studio.

The frontend uses GraphQL for Catalog operations and REST for Loan, Reservation, UserService and Recommendation operations.

Authentication is handled through Keycloak, including registration, login, Google authentication and automatic token refresh.

## Prerequisites

- Node.js 22.12 or newer from a supported release line.
- npm.
- Docker Desktop.
- Kubernetes and kubectl for the Kubernetes environment.

## Environment configuration

The frontend supports two environments.

### Kubernetes — `.env.development`

```dotenv
VITE_API_MODE=gateway
VITE_API_GATEWAY_URL=http://localhost:30080

VITE_KEYCLOAK_URL=http://localhost:30086
VITE_KEYCLOAK_REALM=Library
VITE_KEYCLOAK_CLIENT_ID=library-frontend
```

### Docker Compose — `.env.compose`

```dotenv
VITE_API_MODE=compose

VITE_KEYCLOAK_URL=http://localhost:8081
VITE_KEYCLOAK_REALM=Library
VITE_KEYCLOAK_CLIENT_ID=library-frontend

VITE_CATALOG_URL=http://localhost:18081
VITE_LOAN_URL=http://localhost:18082
VITE_RESERVATION_URL=http://localhost:18083
VITE_USER_URL=http://localhost:18084
VITE_RECOMMENDATION_URL=http://localhost:18085
```

Both configuration files are committed to Git because they only contain public configuration. Passwords, client secrets and private environment overrides must not be committed.

## Development and deployment

### Frontend development against Kubernetes

Start the backend Kubernetes environment using the repository's Kubernetes manifests.

From the repository root:

```powershell
cd Frontend
npm ci
npm test
npm run dev
```

Open [http://localhost:5173](http://localhost:5173).

The frontend uses `.env.development` to communicate with Kong on port 30080 and Keycloak on port 30086.

Frontend changes are automatically reflected in the browser without rebuilding Docker images.

### Frontend development against Docker Compose

Start the Compose environment from the repository root:

```powershell
docker compose up -d --build
docker compose stop library-frontend
```

Start the frontend development server:

```powershell
cd Frontend
npm ci
npm run dev:compose
```

Open [http://localhost:5173](http://localhost:5173).

The frontend uses `.env.compose` to communicate directly with the individual backend APIs without Kong.

### Complete Docker Compose environment

From the repository root:

```powershell
docker compose up -d --build
```

Open [http://localhost:5173](http://localhost:5173).

The root Docker Compose configuration builds and runs the frontend alongside the backend microservices and their dependencies.

To rebuild only the frontend:

```powershell
docker compose up -d --build --no-deps library-frontend
```

To rebuild Catalog and the frontend after GraphQL changes:

```powershell
docker compose up -d --build --no-deps catalog-api library-frontend
```

Stop any frontend development server or Kubernetes frontend port-forward before starting the containerized frontend.

### Kubernetes deployment

The frontend Kubernetes Deployment and Service are located in `kubernetes/frontend/`.

The backend infrastructure, namespace and required secrets must already be configured.

Start Keycloak:

```powershell
kubectl apply -f kubernetes/library-keycloak/
kubectl rollout status deployment/library-keycloak -n library
```

Start Kong if it is not already running:

```powershell
kubectl apply -f kubernetes/api-gateway/
kubectl rollout status deployment/kong -n library
```

Start the frontend:

```powershell
kubectl apply -f kubernetes/frontend/
kubectl rollout status deployment/library-frontend -n library
```

Access the frontend through port forwarding:

```powershell
kubectl port-forward -n library svc/library-frontend 5173:80
```

Keep the port-forward terminal running.

| Application | URL |
|---|---|
| Frontend | http://localhost:5173 |
| Kong API Gateway | http://localhost:30080 |
| Keycloak | http://localhost:30086 |
| Keycloak Administration | http://localhost:30086/admin/ |

If the Kubernetes environment is already running, only the frontend port-forward command is required.

## Authentication

The frontend uses the `library-frontend` Keycloak client with Authorization Code Flow and PKCE.

During registration and login:

1. Keycloak authenticates the user and issues an access token.
2. The frontend calls `POST /api/v1/auth/profile`.
3. UserService creates or retrieves the library profile and synchronizes the `library_user_id` attribute with Keycloak.
4. The frontend forces a token refresh if required.
5. The frontend calls `GET /api/v1/auth/me` to verify the authenticated identity.

Access tokens are automatically refreshed before protected requests when necessary.

Both Keycloak environments must contain the frontend client and the `library-api` audience and `library_user_id` protocol mappers.

Existing Keycloak realms may require manual configuration updates, as startup imports do not overwrite existing realms.

Google authentication requires valid Google OAuth credentials.

## Catalog filtering and API interoperability

Catalog browsing uses the GraphQL `itemsPage` query with server-side pagination, media-type filtering and searching.

Filtering is performed before pagination, ensuring that books and board games are retrieved regardless of their position in the collection.

The frontend demonstrates REST and GraphQL interoperability by combining Catalog metadata from GraphQL with inventory availability from the Loan REST API on the same item details page.

## Publishing a new frontend release

The `.github/workflows/frontend-cicd.yml` workflow runs automatically on pushes to `main`. It calls the reusable frontend CI workflow, then builds and publishes the frontend Docker image to Docker Hub only if CI succeeds.

The image is built with `MODE=development` for the Kubernetes environment and published with two tags:

- `katemic/library-frontend:latest`
- `katemic/library-frontend:frontend-<commit-sha>`

The workflow uses the repository variable `DOCKERHUB_USERNAME` and secret `DOCKERHUB_TOKEN`, shared with the backend publication workflows. The configured username determines the actual Docker Hub namespace.

Kubernetes deployment remains manual. Choose a commit SHA from a successful Frontend CI/CD run on `main`. From the repository root in PowerShell:

```powershell
$releaseSha = "<commit-sha-from-successful-workflow>"
$frontendImage = "katemic/library-frontend:frontend-$releaseSha"
docker buildx imagetools inspect $frontendImage
```

Update the image reference in `kubernetes/frontend/deployment.yaml` and retain:

```yaml
imagePullPolicy: Always
```

Apply the updated manifest:

```powershell
kubectl apply -f kubernetes/frontend/
kubectl rollout status deployment/library-frontend -n library
```

Docker Compose builds the frontend locally using `MODE=compose`, so publishing a new image is not required for Compose development.

## Automated tests and CI

From the repository root:

```powershell
cd Frontend
npm ci
npm test
npm run build
```

The automated tests cover API communication, authentication, profile initialization, token refresh, error handling and Catalog filtering.

Frontend tests and compilation are also executed by `.github/workflows/frontend-ci.yml`.

The frontend CI workflow runs on relevant non-main pushes and pull requests, supports manual dispatch, and is reusable through `workflow_call`. On every push to `main`, the separate frontend CI/CD workflow calls it and automatically publishes the image if CI succeeds. Both workflows run independently of the backend CI/CD workflows. Kubernetes deployment remains manual.

## Troubleshooting

Inspect Kubernetes deployments:

```powershell
kubectl get pods -n library
kubectl get svc -n library
```

Inspect frontend logs:

```powershell
kubectl logs -n library deployment/library-frontend --tail=100
```

Inspect Docker Compose frontend logs:

```powershell
docker compose logs -f library-frontend
```

If the frontend communicates with incorrect API addresses, verify the environment files and Docker build mode.

If authentication fails, verify the Keycloak frontend client, protocol mappers and redirect URI configuration.

If Catalog filtering fails, verify that the latest Catalog backend image is deployed.