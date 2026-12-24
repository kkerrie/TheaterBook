using Xunit;

public class UnitTest1
{
    [Fact]
    public void CheckLogin_EmptyPassword_ReturnsFalse()
    {
        Assert.False(Validation.CheckLogin("admin", ""));
    }

    [Fact]
    public void CheckPerformance_EmptyTitle_ReturnsFalse()
    {
        Assert.False(Validation.CheckPerformance(" ", "Драма", 120));
    }

    [Fact]
    public void CheckPerformance_ValidData_ReturnsTrue()
    {
        Assert.True(Validation.CheckPerformance("Гамлет", "Трагедия", 150));
    }

    [Fact]
    public void CheckPrice_NegativePrice_ReturnsFalse()
    {
        Assert.False(Validation.CheckPrice(-100));
    }
}
