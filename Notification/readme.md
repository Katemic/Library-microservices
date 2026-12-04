Your content is correct. It just needs proper Markdown formatting. Copy everything below directly into your `README.md` file.

Writing

# Notification Service

## Overview

The Notification Service handles email notifications for the library system.

It listens for events from the User, Loan, and Reservation services through RabbitMQ and sends relevant email notifications using the Brevo API.

It also synchronises user email addresses and stores processed notifications in MySQL to prevent duplicate emails.

## Technologies

- ASP.NET Core Worker Service / C#
- RabbitMQ
- MySQL
- Entity Framework Core
- Brevo Email API
- Docker Compose

## Features

- Sends email notifications for loans, fines, and reservations.
- Notifies users when reservations are ready for pickup.
- Synchronises user email addresses from UserService.
- Prevents duplicate notifications.
- Supports dry-run mode for testing without sending emails.
- Uses a dead-letter queue for failed messages.
- Handles duplicate and out-of-order user events using versioning.

## Events

The service listens to the following RabbitMQ exchanges:

| Exchange | Events |
| --- | --- |
| `user.events` | `user.created`, `user.email.updated` |
| `loan.events` | `Fine.Created`, `Fine.Paid`, `Fine.Overdue`, `Loan.Returned`, `Loan.Overdue` |
| `reservation.events` | `reservation.created`, `reservation.ready`, `reservation.cancelled` |

## How It Works

1. RabbitMQ receives events from other microservices.
2. The Notification Service consumes the events.
3. User information is retrieved from the MySQL database.
4. The service generates an appropriate email.
5. Brevo sends the email to the user.
6. Successfully processed notifications are stored in MySQL to prevent duplicates.

## Configuration

Create a `.env` file in the project directory:

env

```env
RabbitMQ__Username=guest
RabbitMQ__Password=guest

MySQL__RootPassword=your_root_password
MySQL__Username=notification
MySQL__Password=your_mysql_password

Brevo__ApiKey=your_brevo_api_key
Brevo__SenderName=Library
Brevo__SenderEmail=your_verified_sender_email
```

### Dry Run Mode

By default, the service runs in dry-run mode, meaning emails are logged but not actually sent.

To enable email delivery, configure:

env

```env
Notification__DryRun=false
```

A valid Brevo API key and verified sender email are required.

## Running the Service

Start the service and its dependencies using Docker Compose:

bash

```bash
docker compose up --build
```

To stop the services:

bash

```bash
docker compose down
```

## Development URLs

| Service | URL |
| --- | --- |
| RabbitMQ Management | [http://localhost:15672](<http://localhost:15672>) |
| MySQL | localhost:3306 |

## Database

The service uses MySQL with two main tables:

- **Users:** Stores user IDs, email addresses, and user versions.
- **ProcessedNotifications:** Stores successfully processed notification events to prevent duplicate emails.

Important: Save the file as `README.md`, not `README.txt`. GitHub will automatically display the formatted headings, tables, lists, and code blocks.
