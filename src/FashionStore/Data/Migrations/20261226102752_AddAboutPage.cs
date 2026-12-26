using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FashionStore.Data.Migrations
{
    public partial class AddAboutPage : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AboutPages",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    Lead = table.Column<string>(type: "character varying(600)", maxLength: 600, nullable: false),
                    Title1 = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    Text1 = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Title2 = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    Text2 = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Title3 = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    Text3 = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    MainImageUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    MainImagePublicId = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    MainImageAlt = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    LeftImageUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    LeftImagePublicId = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    LeftImageAlt = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    RightImageUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    RightImagePublicId = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    RightImageAlt = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AboutPages", x => x.Id);
                    table.CheckConstraint("CK_AboutPages_SingleRow", "\"Id\" = 1");
                });

            // Bu versiyadan sonra giriş təsdiqlənmiş e-poçt tələb edir. Əvvəlki müştərilər hesabsız qalmasın deyə təsdiqlənmiş sayılır
            migrationBuilder.Sql(@"UPDATE ""AspNetUsers"" SET ""EmailConfirmed"" = TRUE WHERE NOT ""EmailConfirmed"";");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AboutPages");
        }
    }
}
