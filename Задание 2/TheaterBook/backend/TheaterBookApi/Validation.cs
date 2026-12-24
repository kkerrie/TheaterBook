// Простые проверки данных, которые вводит пользователь.
public static class Validation
{
    public static bool CheckLogin(string login, string password)
    {
        return !string.IsNullOrWhiteSpace(login) && !string.IsNullOrWhiteSpace(password);
    }

    public static bool CheckPerformance(string title, string genre, int duration)
    {
        return !string.IsNullOrWhiteSpace(title) && title.Trim().Length <= 200
            && !string.IsNullOrWhiteSpace(genre) && genre.Trim().Length <= 100
            && duration > 0 && duration <= 600;
    }

    public static bool CheckPrice(decimal price)
    {
        return price > 0 && price <= 99999999.99m && decimal.Round(price, 2) == price;
    }
}
