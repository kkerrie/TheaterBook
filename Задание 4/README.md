# TheaterBook — веб-система бронирования билетов в театр

## О проекте
TheaterBook — учебный проект для просмотра афиши театра, выбора спектакля и сеанса, бронирования мест и оформления заказов. Проект выполнен по структуре образца VetClinic, но полностью адаптирован под театральную тематику.

## Стек
- C# и ASP.NET Core Minimal API (.NET 10)
- HTML, CSS и JavaScript
- Microsoft SQL Server и SSMS
- ADO.NET (`Microsoft.Data.SqlClient`)
- xUnit для Unit-тестов

## Возможности

| Роль | Возможности |
|---|---|
| Покупатель | Просмотр афиши, поиск, фильтр по жанру, сортировка, выбор сеанса и места, корзина, оформление заказа, просмотр своих заказов |
| Менеджер | Просмотр заказов покупателей и изменение их статусов |
| Администратор | Возможности менеджера, добавление и изменение спектаклей, добавление сеансов |

Система проверяет доступность места перед добавлением в корзину. При оформлении заказа создаются записи в `Orders`, `OrderItems` и `Bookings`, а корзина очищается. Операция выполняется в транзакции. При отмене заказа место освобождается.

## Структура базы данных

В исходной миграции создаются 8 нормализованных таблиц:
`Halls`, `SeatCategories`, `Seats`, `Performances`, `Screenings`, `Customers`, `CustomerPhones`, `Bookings`.

`RawBookings` содержит исходные ненормализованные данные заказчика. Дополнительный скрипт `Setup.sql` добавляет `CartItems`, `Orders` и `OrderItems` для работы веб-приложения.

## Подготовка базы данных в SSMS

1. Откройте SQL Server Management Studio и подключитесь к своему SQL Server.
2. Нажмите **New Query**.
3. Выполните команду:

```sql
CREATE DATABASE TheaterBookDB;
GO
```

4. В новом окне запроса откройте файл `Задание 1/001_from_unnormalized.sql` и нажмите **Execute** или F5. Скрипт создаст ненормализованную таблицу `RawBookings`, восемь нормализованных таблиц и перенесёт данные.
5. Откройте `Задание 4/TheaterBook/backend/TheaterBookApi/Setup.sql`, выберите базу `TheaterBookDB` в списке баз данных и нажмите F5. Скрипт создаст таблицы корзины и заказов и индекс, позволяющий повторно бронировать места после отмены.

## Какие запросы выполнить в SSMS для собственных скриншотов

Готовые снимки экранов приложения и базы данных находятся в корневой папке репозитория: `Screenshots`. Запросы ниже можно использовать для дополнительной проверки данных и создания новых снимков.

### 1. Показать ненормализованные данные

```sql
USE TheaterBookDB;
SELECT * FROM dbo.RawBookings;
```

Сделайте скриншот результата с повторяющимися данными покупателя, спектакля и зала.

### 2. Показать все таблицы базы

```sql
USE TheaterBookDB;
SELECT TABLE_NAME
FROM INFORMATION_SCHEMA.TABLES
WHERE TABLE_TYPE = 'BASE TABLE'
ORDER BY TABLE_NAME;
```

### 3. Показать данные нормализованных таблиц

Выполните по очереди:

```sql
SELECT * FROM dbo.Customers;
SELECT * FROM dbo.Performances;
SELECT * FROM dbo.Screenings;
SELECT * FROM dbo.Halls;
SELECT * FROM dbo.Seats;
SELECT * FROM dbo.SeatCategories;
SELECT * FROM dbo.CustomerPhones;
SELECT * FROM dbo.Bookings;
```

Для новых таблиц после выполнения `Setup.sql`:

```sql
SELECT * FROM dbo.CartItems;
SELECT * FROM dbo.Orders;
SELECT * FROM dbo.OrderItems;
```

### 4. Показать ER-диаграмму

В Object Explorer раскройте `Databases` → `TheaterBookDB` → `Database Diagrams`. Нажмите правой кнопкой на `Database Diagrams` → `New Database Diagram`. Если SSMS предложит установить diagram support objects, согласитесь. Добавьте таблицы и расположите их так, чтобы были видны связи. Сделайте скриншот диаграммы.

### 5. Показать занятые и свободные места

```sql
SELECT sc.Id AS ScreeningId, p.Title, sc.StartTime,
       st.RowNumber, st.SeatNumber,
       CASE WHEN b.Id IS NULL THEN N'Свободно' ELSE N'Занято' END AS SeatStatus
FROM dbo.Screenings sc
JOIN dbo.Performances p ON p.Id = sc.PerformanceId
JOIN dbo.Seats st ON st.HallId = sc.HallId
LEFT JOIN dbo.Bookings b ON b.ScreeningId = sc.Id
    AND b.SeatId = st.Id AND b.Status <> N'Cancelled'
ORDER BY sc.Id, st.RowNumber, st.SeatNumber;
```

### 6. Показать оформленные заказы

После оформления заказа через сайт выполните:

```sql
SELECT o.Id AS OrderId, c.FullName, o.CreatedAt, o.Status,
       p.Title, sc.StartTime, h.Name AS HallName,
       st.RowNumber, st.SeatNumber, oi.Price
FROM dbo.Orders o
JOIN dbo.Customers c ON c.Id = o.CustomerId
JOIN dbo.OrderItems oi ON oi.OrderId = o.Id
JOIN dbo.Bookings b ON b.Id = oi.BookingId
JOIN dbo.Screenings sc ON sc.Id = b.ScreeningId
JOIN dbo.Performances p ON p.Id = sc.PerformanceId
JOIN dbo.Halls h ON h.Id = sc.HallId
JOIN dbo.Seats st ON st.Id = b.SeatId
ORDER BY o.Id DESC;
```

## Запуск сайта

Нужны .NET 10 SDK и SQL Server. Перед первым запуском выполните оба SQL-скрипта, описанных выше. Затем откройте PowerShell в корневой папке репозитория и выполните:

```powershell
dotnet restore ".\Задание 4\TheaterBook\backend\TheaterBookApi\TheaterBookApi.csproj"
dotnet build ".\Задание 4\TheaterBook\backend\TheaterBookApi\TheaterBookApi.csproj"
dotnet run --project ".\Задание 4\TheaterBook\backend\TheaterBookApi\TheaterBookApi.csproj"
```

Откройте в браузере `http://localhost:5069`.

## Учебные учётные записи

В исходных данных `001_from_unnormalized.sql` предусмотрены пользователи:

| Роль | Логин | Пароль |
|---|---|---|
| Покупатель | `elena` | `123` |
| Менеджер | `artem` | `123` |
| Администратор | `olga` | `123` |

Это демонстрационные учётные записи для локальной учебной базы. Для реального использования необходимо заменить пароли на безопасные хеши.

## Тесты

Тесты находятся в `Задание 2/TheaterBook/TheaterBookTests`. Запуск из корневой папки:

```powershell
dotnet test ".\Задание 2\TheaterBook\TheaterBookTests\TheaterBook.Tests.csproj"
```

BlackBox-сценарии описаны в `Задание 2/TheaterBook/BlackBoxTests.md`. Фактический результат тестирования нужно заполнить после выполнения сценариев.
