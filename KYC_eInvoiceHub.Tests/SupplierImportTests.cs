using ClosedXML.Excel;
using KYC_eInvoiceHub.Business.Interfaces;
using KYC_eInvoiceHub.Business.Services;
using KYC_eInvoiceHub.DataAccess.Context;
using KYC_eInvoiceHub.DataAccess.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;

namespace KYC_eInvoiceHub.Tests
{
    /// <summary>Excel import tests (spec: partial import, exact reasons, 2000-row limit, formula sanitising).</summary>
    public class SupplierImportTests
    {
        private static AppDbContext CreateContext()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
                .Options;
            return new AppDbContext(options);
        }

        private static SupplierAccountService CreateService(AppDbContext ctx)
        {
            var email = new Mock<IEmailService>();
            email.Setup(e => e.SendCredentialsEmailAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
                 .ReturnsAsync(true);
            var cfg = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { ["SupplierPortal:TempPasswordExpiryDays"] = "7" })
                .Build();
            return new SupplierAccountService(ctx, email.Object, cfg, Mock.Of<ILogger<SupplierAccountService>>());
        }

        private static MemoryStream BuildWorkbook(string[] headers, IEnumerable<string[]> rows)
        {
            using var wb = new XLWorkbook();
            var ws = wb.AddWorksheet("Suppliers");
            for (var c = 0; c < headers.Length; c++) ws.Cell(1, c + 1).Value = headers[c];
            var r = 2;
            foreach (var row in rows)
            {
                for (var c = 0; c < row.Length; c++) ws.Cell(r, c + 1).SetValue(row[c]);
                r++;
            }
            var ms = new MemoryStream();
            wb.SaveAs(ms);
            ms.Position = 0;
            return ms;
        }

        private static readonly string[] FullHeaders = { "Supplier ID", "Username", "Email" };

        [Fact]
        public async Task Import_MixedFile_CreatesValidRows_ListsFailures()
        {
            using var ctx = CreateContext();
            ctx.Suppliers.Add(new Supplier { SupplierCode = "SUP002", Username = "existing", PasswordHash = "x" });
            await ctx.SaveChangesAsync();

            using var file = BuildWorkbook(FullHeaders, new[]
            {
                new[] { "SUP001", "user1", "user1@example.com" },   // row 2 valid
                new[] { "SUP002", "dupdb", "dupdb@example.com" },   // row 3 exists in DB
                new[] { "SUP001", "dupfile", "dup@example.com" },   // row 4 duplicate in file
                new[] { "SUP003", "", "nouser@example.com" },       // row 5 missing username
                new[] { "", "noid", "noid@example.com" },           // row 6 missing supplier id
                new[] { "SUP004", "bad", "not-an-email" },          // row 7 invalid email
                new[] { "SUP005", "user5", "user5@example.com" },   // row 8 valid
            });

            var result = await CreateService(ctx).ImportFromExcelAsync(file);

            Assert.Equal(7, result.TotalRows);
            Assert.Equal(2, result.CreatedCount);
            Assert.Equal(new[] { "SUP001", "SUP005" }, result.Created.Select(c => c.SupplierCode).OrderBy(c => c).ToArray());
            Assert.Equal(5, result.FailedCount);

            var expected = new Dictionary<int, string>
            {
                [3] = "Supplier ID already exists",
                [4] = "Duplicate in file",
                [5] = "Missing Username",
                [6] = "Missing Supplier ID",
                [7] = "Invalid email"
            };
            foreach (var (row, reason) in expected)
            {
                var fail = Assert.Single(result.Failed, f => f.RowNumber == row);
                Assert.Equal(reason, fail.Reason);
            }
            Assert.Equal(3, await ctx.Suppliers.CountAsync()); // SUP002 + 2 created
        }

        [Fact]
        public async Task Import_WithoutEmailHeader_StillImports()
        {
            using var ctx = CreateContext();
            using var file = BuildWorkbook(new[] { "Supplier ID", "Username" }, new[] { new[] { "SUP010", "user10" } });

            var result = await CreateService(ctx).ImportFromExcelAsync(file);

            Assert.Equal(1, result.CreatedCount);
            Assert.Empty(result.Failed);
        }

        [Fact]
        public async Task Import_2001Rows_IsRejected()
        {
            using var ctx = CreateContext();
            var rows = Enumerable.Range(1, 2001).Select(i => new[] { $"SUP{i:D5}", $"user{i}", "" });
            using var file = BuildWorkbook(FullHeaders, rows);

            await Assert.ThrowsAsync<ArgumentException>(() => CreateService(ctx).ImportFromExcelAsync(file));
            Assert.Equal(0, await ctx.Suppliers.CountAsync());
        }

        [Theory]
        [InlineData("=SUP011")]
        [InlineData("+SUP012")]
        [InlineData("-SUP013")]
        [InlineData("@SUP014")]
        public async Task Import_FormulaLeadingValues_AreNotStoredAsIs(string code)
        {
            using var ctx = CreateContext();
            using var file = BuildWorkbook(FullHeaders, new[] { new[] { code, "=HYPERLINK(\"x\")", "" } });

            await CreateService(ctx).ImportFromExcelAsync(file);

            Assert.DoesNotContain(await ctx.Suppliers.ToListAsync(),
                s => "=+-@".Contains(s.SupplierCode.FirstOrDefault()) || "=+-@".Contains(s.Username.FirstOrDefault()));
        }
    }
}
