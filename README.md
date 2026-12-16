OrderManagement

OrderManagement is the .NET 8 Web API for the order management assignment. It lives in the Tech_Test folder and uses ASP.NET Core and ADO.NET to connect to SQL Server through Microsoft.Data.SqlClient. Entity Framework is not used.

Before running the application, open Tech_Test/Database/01_CreateOrderManagement.sql in SQL Server Management Studio and execute it. The script creates the OrderManagement database, the four tables in the requirement, and the sample product and discount records. The default connection uses Windows authentication for localhost\SQLEXPRESS. If your SQL Server instance is different, update the DefaultConnection setting in Tech_Test/appsettings.json.

In Visual Studio, choose OrderManagement as the startup project and select the HTTP, HTTPS, or IIS Express launch profile. Each profile is configured to open Swagger in a browser. The HTTP profile uses localhost:5260/swagger and the HTTPS profile uses localhost:7220/swagger. To run from a terminal, open the Tech_Test folder and run dotnet run --project OrderManagement.csproj --launch-profile http, then visit localhost:5260/swagger.

The API provides these endpoints:

GET /api/products — list products and rates.
GET /api/discounts — list discount types and values.
POST /api/orders — validate, calculate, and save an order and its lines in one SQL transaction.
GET /api/orders/{orderCode} — retrieve a saved order and its details.

The products endpoint returns each product's ID, name, and rate. The discounts endpoint returns each discount's ID, type, and value. To create an order, send a billing address, a shipping address, and at least one item to the orders endpoint. The order date and remark are optional. Each item needs a product ID and a quantity greater than zero; a discount ID can also be supplied. The API reads prices and discount values from SQL Server rather than accepting them from the request.

The sample data has notebooks priced at 50, pens priced at 200, a fixed discount of 20 per item, and a 10 percent discount. Four notebooks and two pens have a subtotal of 600. Their discounts add up to 120, leaving a grand total of 480. The API returns status 201 when an order is saved, status 400 when the request contains invalid values or unknown product or discount IDs, and status 404 when an order code cannot be found.

Order codes such as SH000001 are generated from the identity value in TrnOrder. The order header and its detail rows are saved in one transaction so a failed save does not leave an incomplete order.
