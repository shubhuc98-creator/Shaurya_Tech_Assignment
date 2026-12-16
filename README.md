# Shaurya_Tech_Assignment

Technical Assignment – Second Round of Interview | Shaurya Technosoft Pvt. Ltd

## Tech_Test

`Tech_Test` is a .NET 8 console application that verifies a SQL Server connection
using ADO.NET (`Microsoft.Data.SqlClient`). It reads the connection string from
the `TECH_TEST_CONNECTION_STRING` environment variable so credentials are not
stored in source code.

### Run on Windows PowerShell

Set the connection string for your SQL Server instance, then run the project:

```powershell
$env:TECH_TEST_CONNECTION_STRING = "Server=localhost;Database=master;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;"
dotnet run --project .\Tech_Test\Tech_Test.csproj
```

For SQL Server Express, use `Server=.\SQLEXPRESS` instead of `Server=localhost`.
For SQL authentication, replace `Integrated Security=True` with
`User ID=<username>;Password=<password>`. Avoid committing connection strings or
passwords to source control. `TrustServerCertificate=True` is suitable only for
local development; use a trusted SQL Server certificate in production.

On success, the application prints the connected server and database. On
failure, it prints the SQL Server error and exits with a non-zero status.
