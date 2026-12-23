# Redil API

REST API for Redil App, the attendance system for the courses ("rediles") of Fundación San Pablo in
El Salvador.

The web app, with screenshots, lives in
[redil-frontend](https://github.com/david-galdamez/redil-frontend).

## What it does

- Manages courses, teachers, students, groups and classes.
- Creates a random attendance token for a class. It expires after two hours, and students use it to
  check in without an account.
- Signs users in with JWT and two roles, `Admin` and `Maestro` (teacher). Five failed
  attempts block the login for 15 minutes.
- Calculates attendance statistics and exports them to Excel or PDF.

## Built with

ASP.NET Core 8, Entity Framework Core, PostgreSQL, FluentValidation, ClosedXML and QuestPDF.

## Run it locally

You need the .NET 8 SDK and a PostgreSQL database.

```sh
dotnet tool install --global dotnet-ef --version "8.*"
cd redil-backend
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Database=redil;Username=postgres;Password=<password>"
dotnet user-secrets set "Jwt:Secret" "<random text of 32 characters or more>"
dotnet ef database update
dotnet run --launch-profile http
```

The API listens on `http://localhost:5270`, with its documentation at `/swagger`.

To register the first administrator, set `Admin:ApiKey` in the same way and send that value in the
`api-key` header of `POST /api/auth/register_admin`. Without the setting, the endpoint stays closed.

Run the tests from the root of the repository. They use an in-memory database:

```sh
dotnet test comu-redil-api.sln
```

## Structure

| Folder         | Contents                                  |
| -------------- | ----------------------------------------- |
| `Controllers`  | HTTP routes                               |
| `Services`     | Business rules                            |
| `Repository`   | Database queries                          |
| `Validators`   | Input validation                          |
| `Migrations`   | Database schema changes                   |
