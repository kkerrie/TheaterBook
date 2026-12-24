USE TheaterBookDB;
GO

IF OBJECT_ID('dbo.RawBookings', 'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM dbo.RawBookings)
    DROP TABLE dbo.RawBookings;
GO

IF OBJECT_ID('dbo.RawBookings', 'U') IS NULL
BEGIN
    IF OBJECT_ID('dbo.Bookings', 'U') IS NOT NULL DROP TABLE dbo.Bookings;
    IF OBJECT_ID('dbo.CustomerPhones', 'U') IS NOT NULL DROP TABLE dbo.CustomerPhones;
    IF OBJECT_ID('dbo.Seats', 'U') IS NOT NULL DROP TABLE dbo.Seats;
    IF OBJECT_ID('dbo.Screenings', 'U') IS NOT NULL DROP TABLE dbo.Screenings;
    IF OBJECT_ID('dbo.Customers', 'U') IS NOT NULL DROP TABLE dbo.Customers;
    IF OBJECT_ID('dbo.SeatCategories', 'U') IS NOT NULL DROP TABLE dbo.SeatCategories;
    IF OBJECT_ID('dbo.Performances', 'U') IS NOT NULL DROP TABLE dbo.Performances;
    IF OBJECT_ID('dbo.Halls', 'U') IS NOT NULL DROP TABLE dbo.Halls;

    CREATE TABLE dbo.RawBookings
    (
        Id              int IDENTITY(1,1) PRIMARY KEY,
        CustomerId      int NOT NULL,
        CustomerName    nvarchar(150) NOT NULL,
        Email           nvarchar(150) NOT NULL,
        Phones          nvarchar(200) NOT NULL,
        Login           nvarchar(50) NOT NULL,
        [Password]      nvarchar(50) NOT NULL,
        Role            nvarchar(20) NOT NULL,
        PerformanceId   int NOT NULL,
        PerformanceTitle nvarchar(200) NOT NULL,
        Genre           nvarchar(100) NOT NULL,
        DurationMinutes int NOT NULL,
        HallId          int NOT NULL,
        HallName        nvarchar(120) NOT NULL,
        HallCapacity    int NOT NULL,
        CategoryId      int NOT NULL,
        CategoryName    nvarchar(80) NOT NULL,
        BasePrice       decimal(10,2) NOT NULL,
        ScreeningId     int NOT NULL,
        StartTime       datetime2 NOT NULL,
        SeatId          int NOT NULL,
        RowNumber       int NOT NULL,
        SeatNumber      int NOT NULL,
        Price           decimal(10,2) NOT NULL,
        PaymentMethod   nvarchar(50) NOT NULL,
        Status          nvarchar(30) NOT NULL,
        BookedAt        datetime2 NOT NULL
    );

    SET IDENTITY_INSERT dbo.RawBookings ON;

    INSERT INTO dbo.RawBookings
        (Id, CustomerId, CustomerName, Email, Phones, Login, [Password], Role,
         PerformanceId, PerformanceTitle, Genre, DurationMinutes,
         HallId, HallName, HallCapacity,
         CategoryId, CategoryName, BasePrice,
         ScreeningId, StartTime, SeatId, RowNumber, SeatNumber,
         Price, PaymentMethod, Status, BookedAt)
    VALUES
        (1, 1, N'Иванова Елена', N'elena@mail.ru',
         N'+7-916-111-22-33; +7-926-444-55-66', N'elena', N'123', N'client',
         1, N'Щелкунчик', N'Балет', 135,
         1, N'Большой зал', 300,
         1, N'Партер', 3500.00,
         1, '2027-01-20T19:00:00', 1, 5, 12, 3500.00, N'Карта', N'Paid', '2026-11-15T18:30:00'),

        (2, 1, N'Иванова Елена', N'elena@mail.ru',
         N'+7-916-111-22-33; +7-926-444-55-66', N'elena', N'123', N'client',
         1, N'Щелкунчик', N'Балет', 135,
         1, N'Большой зал', 300,
         1, N'Партер', 3500.00,
         1, '2027-01-20T19:00:00', 2, 5, 13, 3500.00, N'Карта', N'Paid', '2026-11-15T18:30:00'),

        (3, 2, N'Волков Артём', N'artem.v@example.com',
         N'+7-903-777-88-99', N'artem', N'123', N'manager',
         2, N'Вишнёвый сад', N'Драма', 150,
         2, N'Малый зал', 120,
         2, N'Амфитеатр', 2200.00,
         2, '2027-01-21T18:00:00', 3, 2, 4, 2200.00, N'Наличные', N'Reserved', '2026-11-16T12:10:00'),

        (4, 1, N'Иванова Елена', N'elena@mail.ru',
         N'+7-916-111-22-33; +7-926-444-55-66', N'elena', N'123', N'client',
         3, N'Гамлет', N'Трагедия', 170,
         1, N'Большой зал', 300,
         3, N'Балкон', 1800.00,
         3, '2027-01-22T19:00:00', 4, 1, 8, 1800.00, N'Карта', N'Paid', '2026-11-16T14:45:00'),

        (5, 1, N'Иванова Елена', N'elena@mail.ru',
         N'+7-916-111-22-33; +7-926-444-55-66', N'elena', N'123', N'client',
         3, N'Гамлет', N'Трагедия', 170,
         1, N'Большой зал', 300,
         3, N'Балкон', 1800.00,
         3, '2027-01-22T19:00:00', 5, 1, 9, 1800.00, N'Карта', N'Paid', '2026-11-16T14:45:00'),

        (6, 1, N'Иванова Елена', N'elena@mail.ru',
         N'+7-916-111-22-33; +7-926-444-55-66', N'elena', N'123', N'client',
         3, N'Гамлет', N'Трагедия', 170,
         1, N'Большой зал', 300,
         3, N'Балкон', 1800.00,
         3, '2027-01-22T19:00:00', 6, 1, 10, 1800.00, N'Карта', N'Paid', '2026-11-16T14:45:00'),

        (7, 3, N'Морозова Ольга', N'olga.m@mail.ru',
         N'+7-985-222-33-44', N'olga', N'123', N'admin',
         1, N'Щелкунчик', N'Балет', 135,
         1, N'Большой зал', 300,
         4, N'Ложа', 2600.00,
         1, '2027-01-20T19:00:00', 7, 3, 15, 2600.00, N'Онлайн', N'Cancelled', '2026-11-17T09:20:00');

    SET IDENTITY_INSERT dbo.RawBookings OFF;

    CREATE TABLE dbo.Halls
    (
        Id int IDENTITY(1,1) PRIMARY KEY,
        Name nvarchar(120) NOT NULL,
        Capacity int NOT NULL
    );

    CREATE TABLE dbo.SeatCategories
    (
        Id int IDENTITY(1,1) PRIMARY KEY,
        Name nvarchar(80) NOT NULL,
        BasePrice decimal(10,2) NOT NULL
    );

    CREATE TABLE dbo.Seats
    (
        Id int IDENTITY(1,1) PRIMARY KEY,
        HallId int NOT NULL,
        SeatCategoryId int NOT NULL,
        RowNumber int NOT NULL,
        SeatNumber int NOT NULL
    );

    CREATE TABLE dbo.Performances
    (
        Id int IDENTITY(1,1) PRIMARY KEY,
        Title nvarchar(200) NOT NULL,
        Genre nvarchar(100) NOT NULL,
        DurationMinutes int NOT NULL
    );

    CREATE TABLE dbo.Screenings
    (
        Id int IDENTITY(1,1) PRIMARY KEY,
        PerformanceId int NOT NULL,
        HallId int NOT NULL,
        StartTime datetime2 NOT NULL
    );

    CREATE TABLE dbo.Customers
    (
        Id int IDENTITY(1,1) PRIMARY KEY,
        FullName nvarchar(150) NOT NULL,
        Email nvarchar(150) NOT NULL,
        PrimaryPhone nvarchar(30) NOT NULL,
        Login nvarchar(50) NOT NULL,
        [Password] nvarchar(50) NOT NULL,
        Role nvarchar(20) NOT NULL
    );

    CREATE TABLE dbo.CustomerPhones
    (
        Id int IDENTITY(1,1) PRIMARY KEY,
        CustomerId int NOT NULL,
        PhoneNumber nvarchar(30) NOT NULL
    );

    CREATE TABLE dbo.Bookings
    (
        Id int IDENTITY(1,1) PRIMARY KEY,
        ScreeningId int NOT NULL,
        SeatId int NOT NULL,
        CustomerId int NOT NULL,
        BookedAt datetime2 NOT NULL,
        Price decimal(10,2) NOT NULL,
        PaymentMethod nvarchar(50) NOT NULL,
        Status nvarchar(30) NOT NULL
    );

    SET IDENTITY_INSERT dbo.Halls ON;
    INSERT INTO dbo.Halls (Id, Name, Capacity)
    SELECT DISTINCT HallId, HallName, HallCapacity FROM dbo.RawBookings;
    SET IDENTITY_INSERT dbo.Halls OFF;

    SET IDENTITY_INSERT dbo.SeatCategories ON;
    INSERT INTO dbo.SeatCategories (Id, Name, BasePrice)
    SELECT DISTINCT CategoryId, CategoryName, BasePrice FROM dbo.RawBookings;
    SET IDENTITY_INSERT dbo.SeatCategories OFF;

    SET IDENTITY_INSERT dbo.Performances ON;
    INSERT INTO dbo.Performances (Id, Title, Genre, DurationMinutes)
    SELECT DISTINCT PerformanceId, PerformanceTitle, Genre, DurationMinutes FROM dbo.RawBookings;
    SET IDENTITY_INSERT dbo.Performances OFF;

    SET IDENTITY_INSERT dbo.Customers ON;
    INSERT INTO dbo.Customers (Id, FullName, Email, PrimaryPhone, Login, [Password], Role)
    SELECT DISTINCT CustomerId, CustomerName, Email,
           SUBSTRING(Phones, 1, CHARINDEX(';', Phones + ';') - 1),
           Login, [Password], Role
    FROM dbo.RawBookings;
    SET IDENTITY_INSERT dbo.Customers OFF;

    SET IDENTITY_INSERT dbo.Screenings ON;
    INSERT INTO dbo.Screenings (Id, PerformanceId, HallId, StartTime)
    SELECT DISTINCT ScreeningId, PerformanceId, HallId, StartTime FROM dbo.RawBookings;
    SET IDENTITY_INSERT dbo.Screenings OFF;

    SET IDENTITY_INSERT dbo.Seats ON;
    INSERT INTO dbo.Seats (Id, HallId, SeatCategoryId, RowNumber, SeatNumber)
    SELECT DISTINCT SeatId, HallId, CategoryId, RowNumber, SeatNumber FROM dbo.RawBookings;
    SET IDENTITY_INSERT dbo.Seats OFF;

    SET IDENTITY_INSERT dbo.CustomerPhones ON;
    ;WITH Phones AS
    (
        SELECT DISTINCT r.CustomerId, LTRIM(RTRIM(p.value)) AS PhoneNumber
        FROM dbo.RawBookings AS r
        CROSS APPLY STRING_SPLIT(r.Phones, ';') AS p
    )
    INSERT INTO dbo.CustomerPhones (Id, CustomerId, PhoneNumber)
    SELECT ROW_NUMBER() OVER (ORDER BY CustomerId, PhoneNumber), CustomerId, PhoneNumber
    FROM Phones;
    SET IDENTITY_INSERT dbo.CustomerPhones OFF;

    SET IDENTITY_INSERT dbo.Bookings ON;
    INSERT INTO dbo.Bookings
        (Id, ScreeningId, SeatId, CustomerId, BookedAt, Price, PaymentMethod, Status)
    SELECT Id, ScreeningId, SeatId, CustomerId, BookedAt, Price, PaymentMethod, Status
    FROM dbo.RawBookings;
    SET IDENTITY_INSERT dbo.Bookings OFF;

    DBCC CHECKIDENT('dbo.Halls', RESEED, 2);
    DBCC CHECKIDENT('dbo.SeatCategories', RESEED, 4);
    DBCC CHECKIDENT('dbo.Performances', RESEED, 3);
    DBCC CHECKIDENT('dbo.Customers', RESEED, 3);
    DBCC CHECKIDENT('dbo.Screenings', RESEED, 3);
    DBCC CHECKIDENT('dbo.Seats', RESEED, 7);
    DBCC CHECKIDENT('dbo.CustomerPhones', RESEED, 4);
    DBCC CHECKIDENT('dbo.Bookings', RESEED, 7);

    CREATE UNIQUE INDEX UX_Halls_Name ON dbo.Halls(Name);
    CREATE UNIQUE INDEX UX_Customers_Email ON dbo.Customers(Email);
    CREATE UNIQUE INDEX UX_Seats_Place ON dbo.Seats(HallId, RowNumber, SeatNumber);
    CREATE UNIQUE INDEX UX_Bookings_Seat ON dbo.Bookings(ScreeningId, SeatId);

    ALTER TABLE dbo.Seats ADD CONSTRAINT FK_Seats_Halls
        FOREIGN KEY (HallId) REFERENCES dbo.Halls(Id);
    ALTER TABLE dbo.Seats ADD CONSTRAINT FK_Seats_Categories
        FOREIGN KEY (SeatCategoryId) REFERENCES dbo.SeatCategories(Id);
    ALTER TABLE dbo.Screenings ADD CONSTRAINT FK_Screenings_Performances
        FOREIGN KEY (PerformanceId) REFERENCES dbo.Performances(Id);
    ALTER TABLE dbo.Screenings ADD CONSTRAINT FK_Screenings_Halls
        FOREIGN KEY (HallId) REFERENCES dbo.Halls(Id);
    ALTER TABLE dbo.CustomerPhones ADD CONSTRAINT FK_CustomerPhones_Customers
        FOREIGN KEY (CustomerId) REFERENCES dbo.Customers(Id);
    ALTER TABLE dbo.Bookings ADD CONSTRAINT FK_Bookings_Screenings
        FOREIGN KEY (ScreeningId) REFERENCES dbo.Screenings(Id);
    ALTER TABLE dbo.Bookings ADD CONSTRAINT FK_Bookings_Seats
        FOREIGN KEY (SeatId) REFERENCES dbo.Seats(Id);
    ALTER TABLE dbo.Bookings ADD CONSTRAINT FK_Bookings_Customers
        FOREIGN KEY (CustomerId) REFERENCES dbo.Customers(Id);
END;