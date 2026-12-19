using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace pyttogpanne_api.Migrations;

/// <inheritdoc />
public partial class AboutPage : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AboutPages",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false),
                Intro = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AboutPages", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AboutSections",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                SortOrder = table.Column<int>(type: "integer", nullable: false),
                Title = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                BodyMarkdown = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AboutSections", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AboutLinks",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                AboutSectionId = table.Column<int>(type: "integer", nullable: false),
                SortOrder = table.Column<int>(type: "integer", nullable: false),
                Label = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                Url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AboutLinks", x => x.Id);
                table.ForeignKey(
                    name: "FK_AboutLinks_AboutSections_AboutSectionId",
                    column: x => x.AboutSectionId,
                    principalTable: "AboutSections",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AboutLinks_AboutSectionId",
            table: "AboutLinks",
            column: "AboutSectionId");

        migrationBuilder.InsertData(
            table: "AboutPages",
            columns: ["Id", "Intro"],
            values: [1, "Turmat laget i én panne."]);

        migrationBuilder.InsertData(
            table: "AboutSections",
            columns: ["Id", "SortOrder", "Title", "BodyMarkdown"],
            values: [1, 0, null, null]);

        migrationBuilder.InsertData(
            table: "AboutLinks",
            columns: ["Id", "AboutSectionId", "SortOrder", "Label", "Url"],
            values: [1, 1, 0, "@pyttogpanne", "https://www.instagram.com/pyttogpanne/"]);

        // The seed rows set their own ids, so move the sequences past them.
        migrationBuilder.Sql("""SELECT setval(pg_get_serial_sequence('"AboutSections"', 'Id'), 1);""");
        migrationBuilder.Sql("""SELECT setval(pg_get_serial_sequence('"AboutLinks"', 'Id'), 1);""");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AboutLinks");

        migrationBuilder.DropTable(
            name: "AboutPages");

        migrationBuilder.DropTable(
            name: "AboutSections");
    }
}
