USE TheaterBookDB;
GO

-- Дополнительные таблицы для корзины и оформленных заказов.
IF OBJECT_ID('dbo.CartItems', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.CartItems
    (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        CustomerId INT NOT NULL FOREIGN KEY REFERENCES dbo.Customers(Id) ON DELETE CASCADE,
        ScreeningId INT NOT NULL FOREIGN KEY REFERENCES dbo.Screenings(Id),
        SeatId INT NOT NULL FOREIGN KEY REFERENCES dbo.Seats(Id),
        Price DECIMAL(10,2) NOT NULL CHECK (Price > 0),
        AddedAt DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
        CONSTRAINT UX_CartItems_Screening_Seat UNIQUE (ScreeningId, SeatId)
    );
END;
GO

IF OBJECT_ID('dbo.Orders', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Orders
    (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        CustomerId INT NOT NULL FOREIGN KEY REFERENCES dbo.Customers(Id),
        CreatedAt DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
        Status NVARCHAR(30) NOT NULL DEFAULT N'Новый'
            CHECK (Status IN (N'Новый', N'В работе', N'Выполнен', N'Отменён'))
    );
END;
GO

IF OBJECT_ID('dbo.OrderItems', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.OrderItems
    (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        OrderId INT NOT NULL FOREIGN KEY REFERENCES dbo.Orders(Id),
        BookingId INT NOT NULL UNIQUE FOREIGN KEY REFERENCES dbo.Bookings(Id),
        Price DECIMAL(10,2) NOT NULL CHECK (Price > 0)
    );
END;
GO

-- Освобождаем место после отмены заказа.
IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID('dbo.Bookings') AND name='UX_Bookings_Seat')
    DROP INDEX UX_Bookings_Seat ON dbo.Bookings;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID('dbo.Bookings') AND name='UX_Bookings_Seat_Active')
    CREATE UNIQUE INDEX UX_Bookings_Seat_Active ON dbo.Bookings(ScreeningId,SeatId) WHERE Status <> N'Cancelled';
GO
