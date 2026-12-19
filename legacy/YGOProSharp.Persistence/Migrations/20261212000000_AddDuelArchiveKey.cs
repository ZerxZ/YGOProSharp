using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace YGOProSharp.Persistence.Migrations;

[DbContext(typeof(OperationalDbContext))]
[Migration("20261212000000_AddDuelArchiveKey")]
public sealed class AddDuelArchiveKey : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>("ArchiveKey", "duel_records", maxLength: 64, nullable: true);
        migrationBuilder.CreateIndex("IX_duel_records_ArchiveKey", "duel_records", "ArchiveKey", unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex("IX_duel_records_ArchiveKey", "duel_records");
        migrationBuilder.DropColumn("ArchiveKey", "duel_records");
    }
}
