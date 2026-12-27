using Microsoft.EntityFrameworkCore;

namespace MyArchitecture.Infrastructure.Persistence;

public static class DatabaseSetup
{
    /// <summary>Создаёт базу или дополняет ту, что появилась до учётных записей: сохранённые проекты остаются на месте.</summary>
    public static async Task PrepareAsync(ProjectsDbContext db)
    {
        if (await db.Database.EnsureCreatedAsync()) return;
        var columns = await db.Database.SqlQueryRaw<string>("SELECT name AS Value FROM pragma_table_info('Projects')").ToListAsync();
        if (columns.Contains("OwnerId")) return;

        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("""
            ALTER TABLE "Projects" ADD COLUMN "OwnerId" TEXT NULL;
            ALTER TABLE "Projects" ADD COLUMN "GuestId" TEXT NULL;
            CREATE INDEX "IX_Projects_OwnerId" ON "Projects" ("OwnerId");
            CREATE INDEX "IX_Projects_GuestId" ON "Projects" ("GuestId");
            CREATE TABLE "Users" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_Users" PRIMARY KEY,
                "Email" TEXT NOT NULL, "Name" TEXT NOT NULL, "PasswordHash" TEXT NOT NULL,
                "Role" TEXT NOT NULL, "IsBlocked" INTEGER NOT NULL, "Stamp" TEXT NOT NULL, "CreatedAt" TEXT NOT NULL
            );
            CREATE UNIQUE INDEX "IX_Users_Email" ON "Users" ("Email");
            """);
        await transaction.CommitAsync();
    }
}
