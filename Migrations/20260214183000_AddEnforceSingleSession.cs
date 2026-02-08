using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WebApplication1.Migrations
{
 public partial class AddEnforceSingleSession : Migration
 {
 protected override void Up(MigrationBuilder migrationBuilder)
 {
 migrationBuilder.AddColumn<bool>(
 name: "EnforceSingleSession",
 table: "AspNetUsers",
 type: "bit",
 nullable: false,
 defaultValue: false);
 }

 protected override void Down(MigrationBuilder migrationBuilder)
 {
 migrationBuilder.DropColumn(
 name: "EnforceSingleSession",
 table: "AspNetUsers");
 }
 }
}
