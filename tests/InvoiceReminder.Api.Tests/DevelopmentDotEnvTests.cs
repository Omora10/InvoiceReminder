using InvoiceReminder.Api.Configuration;

namespace InvoiceReminder.Api.Tests;

public sealed class DevelopmentDotEnvTests
{
    [Fact]
    public void Parse_ignores_comments_blank_lines_and_strips_quotes()
    {
        var values = DevelopmentDotEnv.Parse(
        [
            "# comentario",
            "",
            "MONGO_ROOT_USERNAME=invoice_admin",
            "ADMIN_PASSWORD = \"clave con espacios\"",
            "LINEA_INVALIDA",
            "=sin_clave",
        ]);

        Assert.Equal(2, values.Count);
        Assert.Equal("invoice_admin", values["MONGO_ROOT_USERNAME"]);
        Assert.Equal("clave con espacios", values["ADMIN_PASSWORD"]);
    }

    [Fact]
    public void ToSettings_builds_connection_string_and_escapes_credentials()
    {
        var settings = DevelopmentDotEnv.ToSettings(new Dictionary<string, string>
        {
            ["MONGO_ROOT_USERNAME"] = "admin",
            ["MONGO_ROOT_PASSWORD"] = "p@ss:word",
            ["MONGO_PORT"] = "27018",
            ["ADMIN_USERNAME"] = "admin",
            ["ADMIN_PASSWORD"] = "una-clave-larga",
        });

        Assert.Equal("mongodb://admin:p%40ss%3Aword@localhost:27018/?authSource=admin", settings["MongoDb:ConnectionString"]);
        Assert.Equal("admin", settings["Auth:InitialAdmin:Username"]);
        Assert.Equal("una-clave-larga", settings["Auth:InitialAdmin:Password"]);
    }

    [Fact]
    public void ToSettings_uses_default_port_and_skips_incomplete_credentials()
    {
        Assert.Equal(
            "mongodb://u:p@localhost:27017/?authSource=admin",
            DevelopmentDotEnv.ToSettings(new Dictionary<string, string> { ["MONGO_ROOT_USERNAME"] = "u", ["MONGO_ROOT_PASSWORD"] = "p" })["MongoDb:ConnectionString"]);

        Assert.Empty(DevelopmentDotEnv.ToSettings(new Dictionary<string, string> { ["MONGO_ROOT_USERNAME"] = "u" }));
    }
}
