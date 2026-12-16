IF DB_ID(N'OrderManagement') IS NULL
BEGIN
    CREATE DATABASE OrderManagement;
END;
GO

USE OrderManagement;
GO

SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET QUOTED_IDENTIFIER ON;
SET NUMERIC_ROUNDABORT OFF;
GO

IF OBJECT_ID(N'dbo.MstDiscountMaster', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MstDiscountMaster
    (
        Id int NOT NULL CONSTRAINT PK_MstDiscountMaster PRIMARY KEY,
        DiscountType nvarchar(20) NOT NULL,
        Value decimal(18, 2) NOT NULL,
        CONSTRAINT UQ_MstDiscountMaster_DiscountType UNIQUE (DiscountType),
        CONSTRAINT CK_MstDiscountMaster_Value CHECK (Value >= 0),
        CONSTRAINT CK_MstDiscountMaster_Percentage CHECK (DiscountType <> N'Percentage' OR Value <= 100),
        CONSTRAINT CK_MstDiscountMaster_Type CHECK (DiscountType IN (N'Percentage', N'Fixed'))
    );
END;
GO

IF OBJECT_ID(N'dbo.MstProductMaster', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MstProductMaster
    (
        Id int NOT NULL CONSTRAINT PK_MstProductMaster PRIMARY KEY,
        ProductName nvarchar(100) NOT NULL,
        Rate decimal(18, 2) NOT NULL,
        CONSTRAINT UQ_MstProductMaster_ProductName UNIQUE (ProductName),
        CONSTRAINT CK_MstProductMaster_Rate CHECK (Rate >= 0)
    );
END;
GO

IF OBJECT_ID(N'dbo.OrderCodeSequence', N'SO') IS NOT NULL
    DROP SEQUENCE dbo.OrderCodeSequence;
GO

IF OBJECT_ID(N'dbo.TrnOrder', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.TrnOrder
    (
        Id int IDENTITY(1, 1) NOT NULL CONSTRAINT PK_TrnOrder PRIMARY KEY,
        OrderCode AS CONVERT(nvarchar(20),
            N'SH' + CASE
                WHEN Id < 1000000 THEN RIGHT(N'000000' + CONVERT(nvarchar(10), Id), 6)
                ELSE CONVERT(nvarchar(10), Id)
            END) PERSISTED,
        OrderDate datetime2(7) NOT NULL,
        SubTotal decimal(18, 2) NOT NULL,
        TotalDiscount decimal(18, 2) NOT NULL,
        GrandTotal decimal(18, 2) NOT NULL,
        Remark nvarchar(500) NULL,
        BillingAddress nvarchar(500) NOT NULL,
        ShippingAddress nvarchar(500) NOT NULL,
        CONSTRAINT UQ_TrnOrder_OrderCode UNIQUE (OrderCode),
        CONSTRAINT CK_TrnOrder_Totals CHECK
            (SubTotal >= 0 AND TotalDiscount >= 0 AND GrandTotal >= 0 AND GrandTotal = SubTotal - TotalDiscount)
    );
END;
GO

IF ISNULL(COLUMNPROPERTY(OBJECT_ID(N'dbo.TrnOrder'), N'OrderCode', 'IsComputed'), 0) <> 1
BEGIN
    IF COL_LENGTH(N'dbo.TrnOrder', N'OrderCode') IS NOT NULL
       AND EXISTS
       (
           SELECT 1
           FROM dbo.TrnOrder
           WHERE ISNULL(OrderCode, N'') <> CONVERT(nvarchar(20),
               N'SH' + CASE
                   WHEN Id < 1000000 THEN RIGHT(N'000000' + CONVERT(nvarchar(10), Id), 6)
                   ELSE CONVERT(nvarchar(10), Id)
               END)
       )
    BEGIN
        RAISERROR(N'Existing order codes differ from identity-based codes; migrate them before rerunning this script.', 16, 1);
        RETURN;
    END;

    IF COL_LENGTH(N'dbo.TrnOrder', N'OrderCode') IS NOT NULL
    BEGIN
        IF EXISTS
        (
            SELECT 1
            FROM sys.key_constraints
            WHERE parent_object_id = OBJECT_ID(N'dbo.TrnOrder')
              AND name = N'UQ_TrnOrder_OrderCode'
        )
            ALTER TABLE dbo.TrnOrder DROP CONSTRAINT UQ_TrnOrder_OrderCode;

        ALTER TABLE dbo.TrnOrder DROP COLUMN OrderCode;
    END;

    ALTER TABLE dbo.TrnOrder
    ADD OrderCode AS CONVERT(nvarchar(20),
        N'SH' + CASE
            WHEN Id < 1000000 THEN RIGHT(N'000000' + CONVERT(nvarchar(10), Id), 6)
            ELSE CONVERT(nvarchar(10), Id)
        END) PERSISTED;
END;

IF NOT EXISTS
(
    SELECT 1
    FROM sys.key_constraints
    WHERE parent_object_id = OBJECT_ID(N'dbo.TrnOrder')
      AND name = N'UQ_TrnOrder_OrderCode'
)
BEGIN
    ALTER TABLE dbo.TrnOrder
    ADD CONSTRAINT UQ_TrnOrder_OrderCode UNIQUE (OrderCode);
END;
GO

IF OBJECT_ID(N'dbo.TrnOrderDetails', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.TrnOrderDetails
    (
        Id int IDENTITY(1, 1) NOT NULL CONSTRAINT PK_TrnOrderDetails PRIMARY KEY,
        OrderId int NOT NULL,
        ProductId int NOT NULL,
        Quantity int NOT NULL,
        Rate decimal(18, 2) NOT NULL,
        Amount decimal(18, 2) NOT NULL,
        DiscountId int NULL,
        DiscountAmount decimal(18, 2) NOT NULL,
        NetAmount decimal(18, 2) NOT NULL,
        CONSTRAINT FK_TrnOrderDetails_TrnOrder FOREIGN KEY (OrderId) REFERENCES dbo.TrnOrder(Id),
        CONSTRAINT FK_TrnOrderDetails_MstProductMaster FOREIGN KEY (ProductId) REFERENCES dbo.MstProductMaster(Id),
        CONSTRAINT FK_TrnOrderDetails_MstDiscountMaster FOREIGN KEY (DiscountId) REFERENCES dbo.MstDiscountMaster(Id),
        CONSTRAINT CK_TrnOrderDetails_Quantity CHECK (Quantity > 0),
        CONSTRAINT CK_TrnOrderDetails_Amounts CHECK
            (Rate >= 0 AND Amount >= 0 AND DiscountAmount >= 0 AND NetAmount >= 0 AND NetAmount = Amount - DiscountAmount)
    );

    CREATE INDEX IX_TrnOrderDetails_OrderId ON dbo.TrnOrderDetails(OrderId);
END;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.MstDiscountMaster WHERE Id = 1)
    INSERT INTO dbo.MstDiscountMaster (Id, DiscountType, Value) VALUES (1, N'Percentage', 10);

IF NOT EXISTS (SELECT 1 FROM dbo.MstDiscountMaster WHERE Id = 2)
    INSERT INTO dbo.MstDiscountMaster (Id, DiscountType, Value) VALUES (2, N'Fixed', 20);

IF NOT EXISTS (SELECT 1 FROM dbo.MstProductMaster WHERE Id = 1)
    INSERT INTO dbo.MstProductMaster (Id, ProductName, Rate) VALUES (1, N'Notebook', 50);

IF NOT EXISTS (SELECT 1 FROM dbo.MstProductMaster WHERE Id = 2)
    INSERT INTO dbo.MstProductMaster (Id, ProductName, Rate) VALUES (2, N'Pen', 200);

IF NOT EXISTS (SELECT 1 FROM dbo.MstProductMaster WHERE Id = 3)
    INSERT INTO dbo.MstProductMaster (Id, ProductName, Rate) VALUES (3, N'Keyboard', 400);

IF NOT EXISTS (SELECT 1 FROM dbo.MstProductMaster WHERE Id = 4)
    INSERT INTO dbo.MstProductMaster (Id, ProductName, Rate) VALUES (4, N'Mouse', 500);
GO
