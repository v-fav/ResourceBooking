using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ResourceBooking.Infrastructure.Persistence;

namespace ResourceBooking.Tests.Unit;

public sealed class Stage7MigrationTests
{
    [Fact]
    public void GoogleMigration_MatchesModel_AndGeneratesMySqlSql()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseMySql("Server=localhost;Database=unused;Uid=unused;", new MySqlServerVersion(new Version(8, 0, 36)))
            .Options;
        using var db = new AppDbContext(options);
        Assert.False(db.Database.HasPendingModelChanges());
        var sql = db.GetService<IMigrator>().GenerateScript(
            "20261213200000_AddAuthentication", "20261217200000_AddGoogleLogin");
        Assert.Contains("GoogleId", sql);
        Assert.Contains("CREATE UNIQUE INDEX", sql);
        Assert.DoesNotContain("DROP TABLE", sql);
    }
}
