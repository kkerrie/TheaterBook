using Microsoft.Data.SqlClient;
using Microsoft.AspNetCore.Authentication.Cookies;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie();
var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();
string connectionString = builder.Configuration.GetConnectionString("TheaterBook")!;
app.MapGet("/db-check", async () =>
{
    await using var db = new SqlConnection(connectionString);
    await db.OpenAsync();
    await using var cmd = new SqlCommand("SELECT COUNT(*) FROM dbo.Performances", db);
    return Results.Ok(new { performances = Convert.ToInt32(await cmd.ExecuteScalarAsync()) });
});
app.MapGet("/performances", async (string? search) =>
{
    var result = new List<object>();
    await using var db = new SqlConnection(connectionString);
    await db.OpenAsync();
    await using var cmd = new SqlCommand("SELECT Id,Title,Genre,DurationMinutes FROM dbo.Performances WHERE @search IS NULL OR Title LIKE @search ORDER BY Title", db);
    cmd.Parameters.AddWithValue("@search", string.IsNullOrWhiteSpace(search) ? DBNull.Value : "%" + search + "%");
    await using var reader = await cmd.ExecuteReaderAsync();
    while (await reader.ReadAsync()) result.Add(new { id=reader.GetInt32(0), title=reader.GetString(1), genre=reader.GetString(2), duration=reader.GetInt32(3) });
    return Results.Ok(result);
});
app.Run();
