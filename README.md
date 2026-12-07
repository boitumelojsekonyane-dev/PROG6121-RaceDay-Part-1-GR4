# PROG6121-RaceDay-Part-1-GR4
# RACEDAY – Portfolio of Evidence Part 03

## Project Overview

RACEDAY is a full-stack web application designed for the South African running, walking and cycling community. The platform enables participants to discover sporting events, register accounts, enrol in event categories and access race results. Organisers can create and manage events, categories, participant enrolments and race results.

## Technologies Used

- Visual Studio 2026
- C# and .NET 10
- ASP.NET Core MVC
- ASP.NET Core RESTful Web API
- Entity Framework Core
- Microsoft SQL Server
- ASP.NET Core Identity
- JWT Authentication
- Azure Blob Storage using Azurite
- Docker and Docker Compose
- HTML, CSS, JavaScript and Bootstrap
- Git and GitHub

## Project Structure

- RaceDay.API – RESTful Web API, database access, authentication and business logic.
- RaceDay.MVC – User interface and client-side application.
- RaceDayActivitiesDB – Database-related resources.
- docker-compose.yml – API and MVC container configuration.
- Dockerfiles – Container build instructions for the API and MVC applications.

## Participant Functionality

- Account registration and authentication.
- Personal participant dashboard.
- Browse available sporting events.
- View event information and categories.
- Enrol in event categories.
- Duplicate enrolment prevention.
- View and cancel eligible enrolments.
- Access personal race results.

## Organiser Functionality

- Secure organiser authentication.
- Personal organiser dashboard.
- Create, edit and delete eligible events.
- Upload event cover images.
- Manage event categories.
- View participant enrolments.
- Capture and edit race results.
- Automatic race pace calculation.

## Installation Requirements

The following software is required:

- Visual Studio with ASP.NET and web development workloads.
- .NET 10 SDK.
- Microsoft SQL Server and SQL Server Management Studio.
- Docker Desktop.
- Azurite.
- Git.

## Running the Application Using Visual Studio

1. Clone or download the GitHub repository.
2. Open RaceDay.API.slnx in Visual Studio.
3. Restore the required NuGet packages.
4. Create or restore the RaceDayActivitiesDB database using the supplied database resources, including the required Identity tables.
5. Configure the API database connection string.
6. Configure matching JWT secrets in the API and MVC projects using .NET User Secrets.
7. Start Azurite.
8. Configure RaceDay.API and RaceDay.MVC as multiple startup projects, with the API starting first.
9. Run the solution using Ctrl + F5.

Application addresses:

- API: https://localhost:7255
- MVC: https://localhost:7133

## Running the Application Using Docker

Docker Desktop must be running before starting the containers.

The Docker configuration uses a host-based SQL Server Express database and Azurite storage.

Ensure that:

- RaceDayActivitiesDB is available in SQL Server Express.
- SQL Server TCP/IP connectivity is enabled on port 1433.
- A dedicated database login has the necessary database permissions.
- Azurite is running on port 10000.
- A trusted development HTTPS certificate named raceday.pfx is available in the user's .aspnet/https directory.

Configure the following environment variables in PowerShell:

- RACEDAY_CERT_PASSWORD
- RACEDAY_SQL_CONNECTION
- RACEDAY_JWT_KEY

The Docker database connection must use host.docker.internal,1433 as its server address.

The JWT key must be a Base64-encoded key containing at least 32 bytes.

From the solution directory, execute:

```powershell
docker compose config --quiet
docker compose build
docker compose up -d
docker compose ps
```

Docker application addresses:

- API: https://localhost:7256
- MVC: https://localhost:8085

To stop the containers:

```powershell
docker compose down
```

## Azure Blob Storage

The application integrates Azure Blob Storage through Azurite for local development. Organisers can upload event images, which are retrieved through the API and displayed within the MVC application.

## Security

The application implements ASP.NET Core Identity, JWT authentication, password validation, role-based authorisation, HTTPS communication and event ownership restrictions.

Passwords and JWT secrets are excluded from the intended repository configuration and must be configured locally.

## Testing

Functional testing was conducted on participant registration, authentication, event management, category management, enrolments, duplicate enrolment prevention, race results, image uploads and Docker container operation.

Screenshots have been captured to demonstrate the implemented application.

## Known Limitations

- Public organiser registration and approval are not currently enabled. Existing provisioned organiser accounts can access organiser functionality.
- Azure Blob Storage is emulated locally using Azurite.
- Docker requires host-based SQL Server and Azurite services.
- Browser sessions may become invalid after containers are recreated.
- Some organiser dashboard shortcut links may require users to scroll manually to the event listing.
- Not all remaining edge cases were verified before submission.
- The Docker configuration is intended for local development rather than production deployment.

## Conclusion

RACEDAY demonstrates the integration of a RESTful Web API, an MVC client, relational database management, secure authentication, Blob Storage and containerisation within a sporting event management platform.
Part 3 YouTube Link: https://youtu.be/WrXPyoSf4p4
Part 2 YouTube Link: https://youtu.be/b8Bh0G8zqUU
