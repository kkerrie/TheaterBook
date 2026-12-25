using Microsoft.Data.SqlClient;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using System.Security.Claims;

var builder = WebApplication.CreateBuilder(args);
string connectionString = builder.Configuration.GetConnectionString("TheaterBook")!;

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "TheaterBookAuth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Strict;
        options.Events.OnRedirectToLogin = context =>
        {
            context.Response.StatusCode = 401;
            return Task.CompletedTask;
        };
        options.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.StatusCode = 403;
            return Task.CompletedTask;
        };
    });
builder.Services.AddAuthorization();

var app = builder.Build();

app.Use(async (context, next) =>
{
    try { await next(); }
    catch (SqlException ex) when (!context.Response.HasStarted)
    {
        Console.WriteLine(ex.Message);
        context.Response.StatusCode = 500;
        await context.Response.WriteAsJsonAsync("Ошибка базы данных. Проверьте подключение и выполненные SQL-скрипты.");
    }
});

app.UseDefaultFiles();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/db-check", async () =>
{
    await using var db = new SqlConnection(connectionString);
    await db.OpenAsync();
    await using var cmd = new SqlCommand("SELECT COUNT(*) FROM dbo.Performances", db);
    int count = Convert.ToInt32(await cmd.ExecuteScalarAsync());
    return Results.Ok(new { connected = true, performances = count });
});

app.MapPost("/login", async (LoginRequest request, HttpContext context) =>
{
    if (!Validation.CheckLogin(request.Login, request.Password))
        return Results.BadRequest("Заполните логин и пароль.");

    await using var db = new SqlConnection(connectionString);
    await db.OpenAsync();
    await using var cmd = new SqlCommand(
        "SELECT Id, Login, [Password], Role FROM dbo.Customers WHERE Login=@login", db);
    cmd.Parameters.AddWithValue("@login", request.Login.Trim());
    await using var reader = await cmd.ExecuteReaderAsync();
    if (!await reader.ReadAsync())
        return Results.Json("Неверный логин или пароль.", statusCode: 401);

    string savedPassword = reader.GetString(2);
    if (!string.Equals(savedPassword, request.Password, StringComparison.Ordinal))
        return Results.Json("Неверный логин или пароль.", statusCode: 401);

    int id = reader.GetInt32(0);
    string login = reader.GetString(1);
    string role = reader.GetString(3).ToLowerInvariant();
    var claims = new List<Claim>
    {
        new(ClaimTypes.NameIdentifier, id.ToString()),
        new(ClaimTypes.Name, login),
        new(ClaimTypes.Role, role)
    };
    await context.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
        new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)));
    return Results.Ok(new { id, login, role });
});

app.MapPost("/logout", async (HttpContext context) =>
{
    await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.Ok();
});

app.MapGet("/me", (ClaimsPrincipal user) =>
{
    if (user.Identity?.IsAuthenticated != true) return Results.Unauthorized();
    return Results.Ok(new { login = user.Identity.Name, role = user.FindFirstValue(ClaimTypes.Role) });
});

// Каталог: поиск, фильтр по жанру и сортировка по названию или длительности.
app.MapGet("/performances", async (string? search, string? genre, string? sort) =>
{
    var rows = new List<object>();
    string order = sort == "duration" ? "p.DurationMinutes" : "p.Title";
    string direction = sort == "duration_desc" || sort == "title_desc" ? "DESC" : "ASC";
    if (sort == "title_desc") order = "p.Title";
    if (sort == "duration_desc") order = "p.DurationMinutes";
    string sql = $@"SELECT p.Id,p.Title,p.Genre,p.DurationMinutes,
        (SELECT MIN(sc.StartTime) FROM dbo.Screenings sc WHERE sc.PerformanceId=p.Id AND sc.StartTime>GETDATE()) AS NextShow
        FROM dbo.Performances p
        WHERE (@search IS NULL OR p.Title LIKE @search OR p.Genre LIKE @search)
        AND (@genre IS NULL OR p.Genre=@genre)
        ORDER BY {order} {direction}";
    await using var db = new SqlConnection(connectionString);
    await db.OpenAsync();
    await using var cmd = new SqlCommand(sql, db);
    cmd.Parameters.AddWithValue("@search", string.IsNullOrWhiteSpace(search) ? DBNull.Value : "%" + search.Trim() + "%");
    cmd.Parameters.AddWithValue("@genre", string.IsNullOrWhiteSpace(genre) ? DBNull.Value : genre.Trim());
    await using var r = await cmd.ExecuteReaderAsync();
    while (await r.ReadAsync())
        rows.Add(new { id=r.GetInt32(0), title=r.GetString(1), genre=r.GetString(2), duration=r.GetInt32(3),
            nextShow=r.IsDBNull(4) ? "Нет ближайших сеансов" : r.GetDateTime(4).ToString("dd.MM.yyyy HH:mm") });
    return Results.Ok(rows);
});

app.MapGet("/genres", async () =>
{
    var genres = new List<string>();
    await using var db = new SqlConnection(connectionString);
    await db.OpenAsync();
    await using var cmd = new SqlCommand("SELECT Name FROM dbo.Genres ORDER BY Name", db);
    await using var r = await cmd.ExecuteReaderAsync();
    while (await r.ReadAsync()) genres.Add(r.GetString(0));
    return Results.Ok(genres);
});

app.MapPost("/genres", async (NameRequest request, ClaimsPrincipal user) =>
{
    if (!user.IsInRole("admin")) return Results.Forbid();
    string name = request.Name?.Trim() ?? "";
    if (name.Length is < 2 or > 100) return Results.BadRequest("Название жанра должно содержать от 2 до 100 символов.");
    await using var db = new SqlConnection(connectionString);
    await db.OpenAsync();
    await using var check = new SqlCommand("SELECT COUNT(*) FROM dbo.Genres WHERE Name=@name", db);
    check.Parameters.AddWithValue("@name", name);
    if (Convert.ToInt32(await check.ExecuteScalarAsync()) > 0)
        return Results.Conflict("Такой жанр уже существует.");

    await using var cmd = new SqlCommand("INSERT INTO dbo.Genres(Name) VALUES(@name)", db);
    cmd.Parameters.AddWithValue("@name", name);
    await cmd.ExecuteNonQueryAsync();
    return Results.Ok(name);
}).RequireAuthorization();

app.MapGet("/halls", async () =>
{
    var halls = new List<object>();
    await using var db = new SqlConnection(connectionString);
    await db.OpenAsync();
    await using var cmd = new SqlCommand("SELECT Id,Name,Capacity FROM dbo.Halls ORDER BY Name", db);
    await using var r = await cmd.ExecuteReaderAsync();
    while (await r.ReadAsync()) halls.Add(new { id=r.GetInt32(0), name=r.GetString(1), capacity=r.GetInt32(2) });
    return Results.Ok(halls);
});

app.MapPost("/halls", async (HallRequest request, ClaimsPrincipal user) =>
{
    if (!user.IsInRole("admin")) return Results.Forbid();
    string name = request.Name?.Trim() ?? "";
    if (name.Length is < 2 or > 120 || request.Capacity is < 1 or > 1000)
        return Results.BadRequest("Укажите название зала и количество мест от 1 до 1000.");
    await using var db = new SqlConnection(connectionString);
    await db.OpenAsync();
    await using var tx = await db.BeginTransactionAsync();
    await using var check = new SqlCommand("SELECT Id FROM dbo.Halls WHERE Name=@name", db, (SqlTransaction)tx);
    check.Parameters.AddWithValue("@name", name);
    if (await check.ExecuteScalarAsync() is not null) return Results.Conflict("Зал с таким названием уже существует.");
    await using var hallCmd = new SqlCommand("INSERT INTO dbo.Halls(Name,Capacity) OUTPUT INSERTED.Id VALUES(@name,@capacity)", db, (SqlTransaction)tx);
    hallCmd.Parameters.AddWithValue("@name", name);
    hallCmd.Parameters.AddWithValue("@capacity", request.Capacity);
    int hallId = Convert.ToInt32(await hallCmd.ExecuteScalarAsync());
    await using var seatCmd = new SqlCommand(@"DECLARE @category int=(SELECT TOP 1 Id FROM dbo.SeatCategories ORDER BY Id);
        IF @category IS NULL THROW 51000, 'Не найдена категория мест.', 1;
        INSERT INTO dbo.Seats(HallId,SeatCategoryId,RowNumber,SeatNumber)
        SELECT @hall,@category,1,n FROM (SELECT TOP (@capacity) ROW_NUMBER() OVER(ORDER BY (SELECT NULL)) AS n FROM sys.all_objects) x;", db, (SqlTransaction)tx);
    seatCmd.Parameters.AddWithValue("@hall", hallId);
    seatCmd.Parameters.AddWithValue("@capacity", request.Capacity);
    await seatCmd.ExecuteNonQueryAsync();
    await tx.CommitAsync();
    return Results.Ok(new { id=hallId, name, capacity=request.Capacity });
}).RequireAuthorization();

// Изменение зала доступно только администратору. Вместимость можно менять,
// пока у зала нет сеансов: в этом случае места безопасно пересоздаются.
app.MapPut("/halls/{id:int}", async (int id, HallRequest request, ClaimsPrincipal user) =>
{
    if (!user.IsInRole("admin")) return Results.Forbid();
    string name = request.Name?.Trim() ?? "";
    if (name.Length is < 2 or > 120 || request.Capacity is < 1 or > 1000)
        return Results.BadRequest("Укажите название зала и количество мест от 1 до 1000.");
    await using var db = new SqlConnection(connectionString);
    await db.OpenAsync();
    await using var tx = await db.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
    await using (var check = new SqlCommand("SELECT COUNT(*) FROM dbo.Halls WHERE Name=@name AND Id<>@id", db, (SqlTransaction)tx))
    {
        check.Parameters.AddWithValue("@name", name); check.Parameters.AddWithValue("@id", id);
        if (Convert.ToInt32(await check.ExecuteScalarAsync()) > 0) return Results.Conflict("Зал с таким названием уже существует.");
    }
    await using (var exists = new SqlCommand("SELECT COUNT(*) FROM dbo.Halls WHERE Id=@id", db, (SqlTransaction)tx))
    {
        exists.Parameters.AddWithValue("@id", id);
        if (Convert.ToInt32(await exists.ExecuteScalarAsync()) == 0) return Results.NotFound("Зал не найден.");
    }
    await using (var usage = new SqlCommand("SELECT COUNT(*) FROM dbo.Screenings WHERE HallId=@id", db, (SqlTransaction)tx))
    {
        usage.Parameters.AddWithValue("@id", id);
        if (Convert.ToInt32(await usage.ExecuteScalarAsync()) > 0) return Results.Conflict("Нельзя менять вместимость зала, пока у него есть сеансы. Сначала удалите сеансы.");
    }
    await using (var seats = new SqlCommand("DELETE FROM dbo.Seats WHERE HallId=@id", db, (SqlTransaction)tx))
    { seats.Parameters.AddWithValue("@id", id); await seats.ExecuteNonQueryAsync(); }
    await using (var update = new SqlCommand("UPDATE dbo.Halls SET Name=@name,Capacity=@capacity WHERE Id=@id", db, (SqlTransaction)tx))
    {
        update.Parameters.AddWithValue("@name", name); update.Parameters.AddWithValue("@capacity", request.Capacity); update.Parameters.AddWithValue("@id", id);
        await update.ExecuteNonQueryAsync();
    }
    await using (var createSeats = new SqlCommand(@"DECLARE @category int=(SELECT TOP 1 Id FROM dbo.SeatCategories ORDER BY Id);
        IF @category IS NULL THROW 51000, 'Не найдена категория мест.', 1;
        INSERT INTO dbo.Seats(HallId,SeatCategoryId,RowNumber,SeatNumber)
        SELECT @hall,@category,1,n FROM (SELECT TOP (@capacity) ROW_NUMBER() OVER(ORDER BY (SELECT NULL)) AS n FROM sys.all_objects) x;", db, (SqlTransaction)tx))
    { createSeats.Parameters.AddWithValue("@hall", id); createSeats.Parameters.AddWithValue("@capacity", request.Capacity); await createSeats.ExecuteNonQueryAsync(); }
    await tx.CommitAsync();
    return Results.Ok("Данные зала изменены.");
}).RequireAuthorization();

app.MapDelete("/halls/{id:int}", async (int id, ClaimsPrincipal user) =>
{
    if (!user.IsInRole("admin")) return Results.Forbid();
    await using var db = new SqlConnection(connectionString);
    await db.OpenAsync();
    await using var tx = await db.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
    await using (var check = new SqlCommand("SELECT COUNT(*) FROM dbo.Screenings WHERE HallId=@id", db, (SqlTransaction)tx))
    {
        check.Parameters.AddWithValue("@id", id);
        if (Convert.ToInt32(await check.ExecuteScalarAsync()) > 0) return Results.Conflict("Нельзя удалить зал, пока к нему привязаны сеансы. Сначала удалите эти сеансы.");
    }
    await using (var seats = new SqlCommand("DELETE FROM dbo.Seats WHERE HallId=@id", db, (SqlTransaction)tx))
    { seats.Parameters.AddWithValue("@id", id); await seats.ExecuteNonQueryAsync(); }
    await using var hall = new SqlCommand("DELETE FROM dbo.Halls WHERE Id=@id", db, (SqlTransaction)tx);
    hall.Parameters.AddWithValue("@id", id);
    if (await hall.ExecuteNonQueryAsync() == 0) return Results.NotFound("Зал не найден.");
    await tx.CommitAsync();
    return Results.Ok("Зал удалён.");
}).RequireAuthorization();

app.MapGet("/performances/{id:int}/screenings", async (int id) =>
{
    var rows = new List<object>();
    await using var db = new SqlConnection(connectionString);
    await db.OpenAsync();
    await using var cmd = new SqlCommand(@"SELECT s.Id,s.StartTime,h.Name
        FROM dbo.Screenings s JOIN dbo.Halls h ON h.Id=s.HallId
        WHERE s.PerformanceId=@id AND s.StartTime>GETDATE() ORDER BY s.StartTime", db);
    cmd.Parameters.AddWithValue("@id", id);
    await using var r = await cmd.ExecuteReaderAsync();
    while (await r.ReadAsync()) rows.Add(new { id=r.GetInt32(0), start=r.GetDateTime(1).ToString("yyyy-MM-ddTHH:mm"), hall=r.GetString(2) });
    return Results.Ok(rows);
});

app.MapDelete("/screenings/{id:int}", async (int id, ClaimsPrincipal user) =>
{
    if (!user.IsInRole("admin")) return Results.Forbid();
    await using var db = new SqlConnection(connectionString);
    await db.OpenAsync();
    await using var tx = await db.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
    await using (var bookings = new SqlCommand("SELECT COUNT(*) FROM dbo.Bookings WHERE ScreeningId=@id", db, (SqlTransaction)tx))
    {
        bookings.Parameters.AddWithValue("@id", id);
        if (Convert.ToInt32(await bookings.ExecuteScalarAsync()) > 0)
            return Results.Conflict("Нельзя удалить сеанс: на него уже оформлены бронирования.");
    }
    await using (var cart = new SqlCommand("DELETE FROM dbo.CartItems WHERE ScreeningId=@id", db, (SqlTransaction)tx))
    { cart.Parameters.AddWithValue("@id", id); await cart.ExecuteNonQueryAsync(); }
    await using var cmd = new SqlCommand("DELETE FROM dbo.Screenings WHERE Id=@id", db, (SqlTransaction)tx);
    cmd.Parameters.AddWithValue("@id", id);
    if (await cmd.ExecuteNonQueryAsync() == 0) return Results.NotFound("Сеанс не найден.");
    await tx.CommitAsync();
    return Results.Ok("Сеанс удалён.");
}).RequireAuthorization();

app.MapGet("/screenings/{id:int}/seats", async (int id) =>
{
    var rows = new List<object>();
    await using var db = new SqlConnection(connectionString);
    await db.OpenAsync();
    await using var cmd = new SqlCommand(@"SELECT st.Id,st.RowNumber,st.SeatNumber,cat.Name,cat.BasePrice,
        CASE WHEN b.Id IS NULL THEN CAST(0 AS bit) ELSE CAST(1 AS bit) END AS IsTaken
        FROM dbo.Screenings sc JOIN dbo.Seats st ON st.HallId=sc.HallId
        JOIN dbo.SeatCategories cat ON cat.Id=st.SeatCategoryId
        LEFT JOIN dbo.Bookings b ON b.ScreeningId=sc.Id AND b.SeatId=st.Id AND b.Status<>'Cancelled'
        WHERE sc.Id=@id ORDER BY st.RowNumber,st.SeatNumber", db);
    cmd.Parameters.AddWithValue("@id", id);
    await using var r = await cmd.ExecuteReaderAsync();
    while (await r.ReadAsync()) rows.Add(new { id=r.GetInt32(0), row=r.GetInt32(1), seat=r.GetInt32(2),
        category=r.GetString(3), price=r.GetDecimal(4), taken=r.GetBoolean(5) });
    return Results.Ok(rows);
});

app.MapGet("/cart", async (ClaimsPrincipal user) =>
{
    int customerId = GetUserId(user);
    var rows = new List<object>();
    await using var db = new SqlConnection(connectionString);
    await db.OpenAsync();
    await using var cmd = new SqlCommand(@"SELECT c.Id,p.Title,sc.StartTime,h.Name,st.RowNumber,st.SeatNumber,c.Price
        FROM dbo.CartItems c JOIN dbo.Screenings sc ON sc.Id=c.ScreeningId
        JOIN dbo.Performances p ON p.Id=sc.PerformanceId JOIN dbo.Halls h ON h.Id=sc.HallId
        JOIN dbo.Seats st ON st.Id=c.SeatId WHERE c.CustomerId=@customer ORDER BY sc.StartTime", db);
    cmd.Parameters.AddWithValue("@customer", customerId);
    await using var r = await cmd.ExecuteReaderAsync();
    while (await r.ReadAsync()) rows.Add(new { id=r.GetInt32(0), title=r.GetString(1), start=r.GetDateTime(2).ToString("dd.MM.yyyy HH:mm"),
        hall=r.GetString(3), row=r.GetInt32(4), seat=r.GetInt32(5), price=r.GetDecimal(6) });
    return Results.Ok(rows);
}).RequireAuthorization();

app.MapPost("/cart", async (CartRequest request, ClaimsPrincipal user) =>
{
    int customerId = GetUserId(user);
    await using var db = new SqlConnection(connectionString);
    await db.OpenAsync();
    await using var cmd = new SqlCommand(@"SELECT cat.BasePrice FROM dbo.Screenings sc
        JOIN dbo.Seats st ON st.HallId=sc.HallId AND st.Id=@seat
        JOIN dbo.SeatCategories cat ON cat.Id=st.SeatCategoryId
        WHERE sc.Id=@screening AND sc.StartTime>GETDATE()
        AND NOT EXISTS(SELECT 1 FROM dbo.Bookings b WHERE b.ScreeningId=sc.Id AND b.SeatId=st.Id AND b.Status<>'Cancelled')
        AND NOT EXISTS(SELECT 1 FROM dbo.CartItems c WHERE c.ScreeningId=sc.Id AND c.SeatId=st.Id)", db);
    cmd.Parameters.AddWithValue("@seat", request.SeatId);
    cmd.Parameters.AddWithValue("@screening", request.ScreeningId);
    object? price = await cmd.ExecuteScalarAsync();
    if (price == null) return Results.Conflict("Это место уже занято или сеанс недоступен.");
    await using var insert = new SqlCommand("INSERT INTO dbo.CartItems(CustomerId,ScreeningId,SeatId,Price) VALUES(@customer,@screening,@seat,@price)", db);
    insert.Parameters.AddWithValue("@customer", customerId);
    insert.Parameters.AddWithValue("@screening", request.ScreeningId);
    insert.Parameters.AddWithValue("@seat", request.SeatId);
    insert.Parameters.AddWithValue("@price", price);
    await insert.ExecuteNonQueryAsync();
    return Results.Ok("Билет добавлен в корзину.");
}).RequireAuthorization();

app.MapDelete("/cart/{id:int}", async (int id, ClaimsPrincipal user) =>
{
    await using var db = new SqlConnection(connectionString);
    await db.OpenAsync();
    await using var cmd = new SqlCommand("DELETE FROM dbo.CartItems WHERE Id=@id AND CustomerId=@customer", db);
    cmd.Parameters.AddWithValue("@id", id);
    cmd.Parameters.AddWithValue("@customer", GetUserId(user));
    return await cmd.ExecuteNonQueryAsync() == 0 ? Results.NotFound("Билет не найден.") : Results.Ok();
}).RequireAuthorization();

app.MapPost("/checkout", async (ClaimsPrincipal user) =>
{
    int customerId = GetUserId(user);
    await using var db = new SqlConnection(connectionString);
    await db.OpenAsync();
    await using var tx = await db.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
    try
    {
        var cart = new List<(int Id,int Screening,int Seat,decimal Price)>();
        await using (var read = new SqlCommand("SELECT Id,ScreeningId,SeatId,Price FROM dbo.CartItems WITH (UPDLOCK,HOLDLOCK) WHERE CustomerId=@customer", db, (SqlTransaction)tx))
        {
            read.Parameters.AddWithValue("@customer", customerId);
            await using var r = await read.ExecuteReaderAsync();
            while (await r.ReadAsync()) cart.Add((r.GetInt32(0),r.GetInt32(1),r.GetInt32(2),r.GetDecimal(3)));
        }
        if (cart.Count == 0) return Results.BadRequest("Корзина пуста.");
        await using (var check = new SqlCommand(@"SELECT COUNT(*) FROM dbo.CartItems c JOIN dbo.Screenings s ON s.Id=c.ScreeningId
            WHERE c.CustomerId=@customer AND s.StartTime<=GETDATE()", db, (SqlTransaction)tx))
        {
            check.Parameters.AddWithValue("@customer", customerId);
            if (Convert.ToInt32(await check.ExecuteScalarAsync()) > 0) return Results.Conflict("Один из сеансов уже начался. Обновите корзину.");
        }
        int orderId;
        await using (var create = new SqlCommand("INSERT INTO dbo.Orders(CustomerId) OUTPUT INSERTED.Id VALUES(@customer)", db, (SqlTransaction)tx))
        {
            create.Parameters.AddWithValue("@customer", customerId);
            orderId = Convert.ToInt32(await create.ExecuteScalarAsync());
        }
        foreach (var item in cart)
        {
            await using var booking = new SqlCommand(@"INSERT INTO dbo.Bookings(ScreeningId,SeatId,CustomerId,BookedAt,Price,PaymentMethod,Status)
                OUTPUT INSERTED.Id VALUES(@screening,@seat,@customer,SYSDATETIME(),@price,N'Онлайн',N'Reserved')", db, (SqlTransaction)tx);
            booking.Parameters.AddWithValue("@screening", item.Screening);
            booking.Parameters.AddWithValue("@seat", item.Seat);
            booking.Parameters.AddWithValue("@customer", customerId);
            booking.Parameters.AddWithValue("@price", item.Price);
            int bookingId = Convert.ToInt32(await booking.ExecuteScalarAsync());
            await using var detail = new SqlCommand("INSERT INTO dbo.OrderItems(OrderId,BookingId,Price) VALUES(@order,@booking,@price)", db, (SqlTransaction)tx);
            detail.Parameters.AddWithValue("@order", orderId);
            detail.Parameters.AddWithValue("@booking", bookingId);
            detail.Parameters.AddWithValue("@price", item.Price);
            await detail.ExecuteNonQueryAsync();
        }
        await using (var clear = new SqlCommand("DELETE FROM dbo.CartItems WHERE CustomerId=@customer", db, (SqlTransaction)tx))
        {
            clear.Parameters.AddWithValue("@customer", customerId);
            await clear.ExecuteNonQueryAsync();
        }
        await tx.CommitAsync();
        return Results.Ok(new { orderId, total = cart.Sum(x => x.Price) });
    }
    catch
    {
        await tx.RollbackAsync();
        throw;
    }
}).RequireAuthorization();

app.MapGet("/orders", async (ClaimsPrincipal user) =>
{
    var rows = new List<object>();
    await using var db = new SqlConnection(connectionString);
    await db.OpenAsync();
    string sql = @"SELECT o.Id,o.Status,c.FullName,p.Title,sc.StartTime,h.Name,st.RowNumber,st.SeatNumber,oi.Price
        FROM dbo.Orders o JOIN dbo.Customers c ON c.Id=o.CustomerId
        JOIN dbo.OrderItems oi ON oi.OrderId=o.Id JOIN dbo.Bookings b ON b.Id=oi.BookingId
        JOIN dbo.Screenings sc ON sc.Id=b.ScreeningId JOIN dbo.Performances p ON p.Id=sc.PerformanceId
        JOIN dbo.Halls h ON h.Id=sc.HallId JOIN dbo.Seats st ON st.Id=b.SeatId";
    if (!user.IsInRole("manager") && !user.IsInRole("admin")) sql += " WHERE o.CustomerId=@customer";
    sql += " ORDER BY o.Id DESC";
    await using var cmd = new SqlCommand(sql, db);
    if (!user.IsInRole("manager") && !user.IsInRole("admin")) cmd.Parameters.AddWithValue("@customer", GetUserId(user));
    await using var r = await cmd.ExecuteReaderAsync();
    while (await r.ReadAsync()) rows.Add(new { id=r.GetInt32(0), status=r.GetString(1), customer=r.GetString(2),
        title=r.GetString(3), start=r.GetDateTime(4).ToString("dd.MM.yyyy HH:mm"), hall=r.GetString(5),
        row=r.GetInt32(6), seat=r.GetInt32(7), price=r.GetDecimal(8) });
    return Results.Ok(rows);
}).RequireAuthorization();

app.MapPut("/orders/{id:int}", async (int id, OrderStatusRequest request, ClaimsPrincipal user) =>
{
    if (!user.IsInRole("manager") && !user.IsInRole("admin")) return Results.Forbid();
    if (request.Status is not ("Новый" or "В работе" or "Выполнен" or "Отменён"))
        return Results.BadRequest("Выберите корректный статус заказа.");
    await using var db = new SqlConnection(connectionString);
    await db.OpenAsync();
    await using var tx = await db.BeginTransactionAsync();
    await using var cmd = new SqlCommand("UPDATE dbo.Orders SET Status=@status WHERE Id=@id", db, (SqlTransaction)tx);
    cmd.Parameters.AddWithValue("@status", request.Status);
    cmd.Parameters.AddWithValue("@id", id);
    if (await cmd.ExecuteNonQueryAsync() == 0) return Results.NotFound("Заказ не найден.");
    cmd.CommandText = @"UPDATE b SET Status=CASE WHEN @status=N'Отменён' THEN N'Cancelled' ELSE N'Reserved' END
        FROM dbo.Bookings b JOIN dbo.OrderItems oi ON oi.BookingId=b.Id WHERE oi.OrderId=@id";
    await cmd.ExecuteNonQueryAsync();
    await tx.CommitAsync();
    return Results.Ok("Статус заказа изменён.");
}).RequireAuthorization();

app.MapPost("/performances", async (PerformanceRequest request, ClaimsPrincipal user) =>
{
    if (!user.IsInRole("admin")) return Results.Forbid();
    if (!Validation.CheckPerformance(request.Title, request.Genre, request.Duration)) return Results.BadRequest("Проверьте название, жанр и длительность.");
    await using var db = new SqlConnection(connectionString);
    await db.OpenAsync();
    await using var cmd = new SqlCommand("INSERT INTO dbo.Performances(Title,Genre,DurationMinutes) OUTPUT INSERTED.Id VALUES(@title,@genre,@duration)", db);
    cmd.Parameters.AddWithValue("@title", request.Title.Trim());
    cmd.Parameters.AddWithValue("@genre", request.Genre.Trim());
    cmd.Parameters.AddWithValue("@duration", request.Duration);
    int id = Convert.ToInt32(await cmd.ExecuteScalarAsync());
    return Results.Ok(new { id, message = "Спектакль добавлен." });
}).RequireAuthorization();

app.MapPut("/performances/{id:int}", async (int id, PerformanceRequest request, ClaimsPrincipal user) =>
{
    if (!user.IsInRole("admin")) return Results.Forbid();
    if (!Validation.CheckPerformance(request.Title, request.Genre, request.Duration)) return Results.BadRequest("Проверьте данные спектакля.");
    await using var db = new SqlConnection(connectionString);
    await db.OpenAsync();
    await using var cmd = new SqlCommand("UPDATE dbo.Performances SET Title=@title,Genre=@genre,DurationMinutes=@duration WHERE Id=@id", db);
    cmd.Parameters.AddWithValue("@title", request.Title.Trim());
    cmd.Parameters.AddWithValue("@genre", request.Genre.Trim());
    cmd.Parameters.AddWithValue("@duration", request.Duration);
    cmd.Parameters.AddWithValue("@id", id);
    return await cmd.ExecuteNonQueryAsync() == 0 ? Results.NotFound("Спектакль не найден.") : Results.Ok("Данные спектакля изменены.");
}).RequireAuthorization();

app.MapPost("/screenings", async (ScreeningRequest request, ClaimsPrincipal user) =>
{
    if (!user.IsInRole("admin")) return Results.Forbid();
    if (request.StartTime <= DateTime.Now) return Results.BadRequest("Дата сеанса должна быть в будущем.");
    await using var db = new SqlConnection(connectionString);
    await db.OpenAsync();
    await using var cmd = new SqlCommand("INSERT INTO dbo.Screenings(PerformanceId,HallId,StartTime) VALUES(@performance,@hall,@start)", db);
    cmd.Parameters.AddWithValue("@performance", request.PerformanceId);
    cmd.Parameters.AddWithValue("@hall", request.HallId);
    cmd.Parameters.AddWithValue("@start", request.StartTime);
    await cmd.ExecuteNonQueryAsync();
    return Results.Ok("Сеанс добавлен.");
}).RequireAuthorization();

app.Run();

static int GetUserId(ClaimsPrincipal user) => int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
public record LoginRequest(string Login, string Password);
public record CartRequest(int ScreeningId, int SeatId);
public record OrderStatusRequest(string Status);
public record PerformanceRequest(string Title, string Genre, int Duration);
public record NameRequest(string Name);
public record HallRequest(string Name, int Capacity);
public record ScreeningRequest(int PerformanceId, int HallId, DateTime StartTime);
