using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyAiChatApp.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddImageDataToDocument : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte[]>(
                name: "ImageData",
                table: "Documents",
                type: "bytea",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ImageMimeType",
                table: "Documents",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ImageData",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "ImageMimeType",
                table: "Documents");
        }
    }
}
