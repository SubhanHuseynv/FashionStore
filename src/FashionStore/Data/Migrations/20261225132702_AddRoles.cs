using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FashionStore.Data.Migrations
{
    public partial class AddRoles : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "AspNetRoles",
                columns: new[] { "Id", "ConcurrencyStamp", "Name", "NormalizedName" },
                values: new object[,]
                {
                    { new Guid("6f0a3c52-6a0e-4a51-9d2f-0c1b5f6d7a01"), "6f0a3c52-6a0e-4a51-9d2f-0c1b5f6d7a01", "Admin", "ADMIN" },
                    { new Guid("6f0a3c52-6a0e-4a51-9d2f-0c1b5f6d7a02"), "6f0a3c52-6a0e-4a51-9d2f-0c1b5f6d7a02", "Customer", "CUSTOMER" }
                });
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "AspNetRoles",
                keyColumn: "Id",
                keyValue: new Guid("6f0a3c52-6a0e-4a51-9d2f-0c1b5f6d7a01"));

            migrationBuilder.DeleteData(
                table: "AspNetRoles",
                keyColumn: "Id",
                keyValue: new Guid("6f0a3c52-6a0e-4a51-9d2f-0c1b5f6d7a02"));
        }
    }
}
