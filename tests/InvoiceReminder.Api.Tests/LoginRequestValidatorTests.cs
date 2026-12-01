using InvoiceReminder.Api.Auth;

namespace InvoiceReminder.Api.Tests;

public sealed class LoginRequestValidatorTests
{
    private static Dictionary<string, string[]> Validate(string? username, string? password) =>
        LoginRequestValidator.Validate(new AuthEndpoints.LoginRequest(username, password));

    [Fact]
    public void Valid_request_has_no_errors()
    {
        Assert.Empty(Validate("admin", "una-clave-larga"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Username_is_required(string? username)
    {
        Assert.Contains("username", Validate(username, "una-clave-larga").Keys);
    }

    [Theory]
    [InlineData("admin con espacios")]
    [InlineData("admin<script>")]
    [InlineData("usuario@correo")]
    public void Username_rejects_characters_outside_the_allowed_set(string username)
    {
        Assert.Contains("username", Validate(username, "una-clave-larga").Keys);
    }

    [Fact]
    public void Username_rejects_more_than_max_length()
    {
        Assert.Contains("username", Validate(new string('a', LoginRequestValidator.UsernameMaxLength + 1), "una-clave-larga").Keys);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("corta")]
    public void Password_requires_minimum_length(string? password)
    {
        Assert.Contains("password", Validate("admin", password).Keys);
    }

    [Fact]
    public void Password_rejects_more_than_max_length()
    {
        Assert.Contains("password", Validate("admin", new string('x', LoginRequestValidator.PasswordMaxLength + 1)).Keys);
    }
}
