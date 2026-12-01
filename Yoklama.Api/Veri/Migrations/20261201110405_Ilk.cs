using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Yoklama.Api.Veri.Migrations
{
    /// <inheritdoc />
    public partial class Ilk : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Ogrenci",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    OgrenciNo = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    AdSoyad = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    RizaTarihi = table.Column<DateTime>(type: "TEXT", nullable: true),
                    RizaSurumu = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Ogrenci", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Ogretmen",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    AdSoyad = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Eposta = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    SifreHash = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Ogretmen", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Ders",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Kod = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Ad = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    OgretmenId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Ders", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Ders_Ogretmen_OgretmenId",
                        column: x => x.OgretmenId,
                        principalTable: "Ogretmen",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DersOgrenci",
                columns: table => new
                {
                    DersId = table.Column<int>(type: "INTEGER", nullable: false),
                    OgrenciId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DersOgrenci", x => new { x.DersId, x.OgrenciId });
                    table.ForeignKey(
                        name: "FK_DersOgrenci_Ders_DersId",
                        column: x => x.DersId,
                        principalTable: "Ders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DersOgrenci_Ogrenci_OgrenciId",
                        column: x => x.OgrenciId,
                        principalTable: "Ogrenci",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Oturum",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    DersId = table.Column<int>(type: "INTEGER", nullable: false),
                    Baslangic = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Bitis = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Durum = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Oturum", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Oturum_Ders_DersId",
                        column: x => x.DersId,
                        principalTable: "Ders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Yoklama",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    OturumId = table.Column<int>(type: "INTEGER", nullable: false),
                    OgrenciId = table.Column<int>(type: "INTEGER", nullable: false),
                    Zaman = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Kaynak = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    Mesafe = table.Column<double>(type: "REAL", nullable: true),
                    Geldi = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: true),
                    DuzeltenOgretmenId = table.Column<int>(type: "INTEGER", nullable: true),
                    DuzeltmeZamani = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Yoklama", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Yoklama_Ogrenci_OgrenciId",
                        column: x => x.OgrenciId,
                        principalTable: "Ogrenci",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Yoklama_Ogretmen_DuzeltenOgretmenId",
                        column: x => x.DuzeltenOgretmenId,
                        principalTable: "Ogretmen",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Yoklama_Oturum_OturumId",
                        column: x => x.OturumId,
                        principalTable: "Oturum",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Ders_Kod",
                table: "Ders",
                column: "Kod",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Ders_OgretmenId",
                table: "Ders",
                column: "OgretmenId");

            migrationBuilder.CreateIndex(
                name: "IX_DersOgrenci_OgrenciId",
                table: "DersOgrenci",
                column: "OgrenciId");

            migrationBuilder.CreateIndex(
                name: "IX_Ogrenci_OgrenciNo",
                table: "Ogrenci",
                column: "OgrenciNo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Ogretmen_Eposta",
                table: "Ogretmen",
                column: "Eposta",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Oturum_DersId_Baslangic",
                table: "Oturum",
                columns: new[] { "DersId", "Baslangic" });

            migrationBuilder.CreateIndex(
                name: "IX_Oturum_DersId_TekAcik",
                table: "Oturum",
                column: "DersId",
                unique: true,
                filter: "\"Durum\" = 'acik'");

            migrationBuilder.CreateIndex(
                name: "IX_Yoklama_DuzeltenOgretmenId",
                table: "Yoklama",
                column: "DuzeltenOgretmenId");

            migrationBuilder.CreateIndex(
                name: "IX_Yoklama_OgrenciId",
                table: "Yoklama",
                column: "OgrenciId");

            migrationBuilder.CreateIndex(
                name: "IX_Yoklama_OturumId_OgrenciId",
                table: "Yoklama",
                columns: new[] { "OturumId", "OgrenciId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DersOgrenci");

            migrationBuilder.DropTable(
                name: "Yoklama");

            migrationBuilder.DropTable(
                name: "Ogrenci");

            migrationBuilder.DropTable(
                name: "Oturum");

            migrationBuilder.DropTable(
                name: "Ders");

            migrationBuilder.DropTable(
                name: "Ogretmen");
        }
    }
}
