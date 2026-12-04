Recommendation Service
Overview

The Recommendation Service provides personalised library item recommendations based on users' borrowing history.

It uses Neo4j to find relevant items based on shared genres, tags, creators, and borrowing patterns. Ollama (Llama 3.2) is used to rank recommendations and generate explanations.

If Ollama is unavailable, the service automatically falls back to graph-based recommendations.

The service receives events from the User, Catalog, and Loan services through RabbitMQ to keep its graph database updated.

Technologies
ASP.NET Core / C#
Neo4j
RabbitMQ
Ollama (Llama 3.2)
Keycloak
Docker Compose
Features
Personalised item recommendations.
Recommendations based on similar borrowing patterns.
Popular item recommendations for new users.
AI-powered recommendation ranking and explanations.
Graph-based fallback when AI is unavailable.
Event-driven synchronisation with other services.
JWT authentication and role-based authorisation.
How It Works
RabbitMQ delivers user, catalog, and loan events.
The service processes the events and updates Neo4j.
When recommendations are requested, Neo4j finds relevant candidate items.
Ollama ranks the candidates and generates explanations.
The recommendations are returned through the REST API.
API Endpoints
Method	Endpoint	Description
GET	/api/v1/	Service status
GET	/api/v1/health/neo4j	Neo4j connection status
GET	/api/v1/recommendations/{loanerId}	Get recommendations

The recommendations endpoint accepts an optional count query parameter (default: 5, maximum: 20).

All endpoints require authentication except where otherwise configured.

Configuration

The service uses environment variables for its connections and credentials.

Create a .env file in the project directory:

env
NEO4J_PASSWORD=your_neo4j_password
RABBITMQ_USER=your_rabbitmq_user
RABBITMQ_PASSWORD=your_rabbitmq_password


Ollama must be running on the host machine with the Llama 3.2 model installed.

bash
ollama pull llama3.2
ollama serve

Running the Service

Start the service and its dependencies using Docker Compose:

bash
docker compose up --build

Development URLs
Service	URL
Recommendation API	http://localhost:8080
Swagger UI	http://localhost:8080/swagger
Neo4j Browser	http://localhost:7474
RabbitMQ Management	http://localhost:15672