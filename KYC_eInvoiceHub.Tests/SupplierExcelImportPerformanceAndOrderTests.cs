using System.Collections.Concurrent;
using ClosedXML.Excel;
using KYC_eInvoiceHub.Business.Services;
using KYC_eInvoiceHub.DataAccess.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Xunit;

namespace KYC_eInvoiceHub.Tests
{
    public class SupplierExcelImportPerformanceAndOrderTests
    {
        private sealed class CapturingLogger<T> : ILogger<T>
        {
            public ConcurrentBag<string> Messages { get; } = new();

            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;
            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                Messages.Add(formatter(state, exception));
            }
        }

        private static AppDbContext CreateInMemoryDb()
        {
            var opts = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"ExcelImportTest_{Guid.NewGuid():N}")
                .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
                .Options;
            var db = new AppDbContext(opts);
            db.Database.EnsureCreated();
            return db;
        }

        private static MemoryStream BuildExcelWorkbook(IReadOnlyList<(string Code, string Name, string? Email)> rows)
        {
            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("Suppliers");
            ws.Cell(1, 1).Value = "Supplier ID";
            ws.Cell(1, 2).Value = "Username";
            ws.Cell(1, 3).Value = "Email";

            for (int i = 0; i < rows.Count; i++)
            {
                int r = i + 2;
                ws.Cell(r, 1).Value = rows[i].Code;
                ws.Cell(r, 2).Value = rows[i].Name;
                if (rows[i].Email != null)
                {
                    ws.Cell(r, 3).Value = rows[i].Email;
                }
            }

            var ms = new MemoryStream();
            wb.SaveAs(ms);
            ms.Position = 0;
            return ms;
        }

        [Fact]
        public async Task ImportFromExcelAsync_1000Rows_CompletesPreservingRowOrder_ReportsFailedRows_AndNeverStoresOrLogsPlainPasswords()
        {
            await using var db = CreateInMemoryDb();

            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["SupplierPortal:TempPasswordExpiryDays"] = "7",
                    ["SupplierPortal:MaxImportRows"] = "2000"
                    // Omit TempPasswordBcryptCost to assert default = 10
                })
                .Build();

            var logger = new CapturingLogger<SupplierAccountService>();
            var service = new SupplierAccountService(db, config, logger);

            // Build 1,000 rows: 995 valid + 5 intentionally invalid at specific Excel row numbers
            var rows = new List<(string Code, string Name, string? Email)>(1000);
            var expectedValidOrder = new List<string>(995);

            for (int i = 1; i <= 1000; i++)
            {
                int excelRow = i + 1; // row 1 is header
                if (excelRow == 3)
                {
                    // Missing Supplier ID
                    rows.Add(("", $"MissingCode Co {i}", $"s{i}@example.ae"));
                }
                else if (excelRow == 250)
                {
                    // Missing Username
                    rows.Add(($"SUP-{i:D4}", "", $"s{i}@example.ae"));
                }
                else if (excelRow == 500)
                {
                    // Invalid email
                    rows.Add(($"SUP-{i:D4}", $"BadEmail Co {i}", "not-an-email"));
                }
                else if (excelRow == 750)
                {
                    // Duplicate in file (repeats SUP-0001)
                    rows.Add(("SUP-0001", $"Dup Co {i}", $"s{i}@example.ae"));
                }
                else if (excelRow == 1001)
                {
                    // Invalid email on final row
                    rows.Add(($"SUP-{i:D4}", $"LastBad Co {i}", "bad@"));
                }
                else
                {
                    var code = $"SUP-{i:D4}";
                    rows.Add((code, $"Supplier {i}", $"sup{i}@example.ae"));
                    expectedValidOrder.Add(code);
                }
            }

            using var stream = BuildExcelWorkbook(rows);
            var summary = await service.ImportFromExcelAsync(stream, adminId: null);

            Assert.Equal(1000, summary.TotalRows);
            Assert.Equal(995, summary.CreatedCount);
            Assert.Equal(995, summary.Created.Count);
            Assert.Equal(5, summary.FailedCount);
            Assert.Equal(5, summary.Failed.Count);

            // Verify exact original row order is preserved
            var actualCreatedOrder = summary.Created.Select(c => c.SupplierCode).ToList();
            Assert.Equal(expectedValidOrder, actualCreatedOrder);

            // Verify failed rows report exact Excel row numbers and reasons
            Assert.Collection(
                summary.Failed,
                f => { Assert.Equal(3, f.RowNumber); Assert.Contains("Missing Supplier ID", f.Reason); },
                f => { Assert.Equal(250, f.RowNumber); Assert.Contains("Missing Username", f.Reason); },
                f => { Assert.Equal(500, f.RowNumber); Assert.Contains("Invalid email", f.Reason); },
                f => { Assert.Equal(750, f.RowNumber); Assert.Contains("Duplicate in file", f.Reason); },
                f => { Assert.Equal(1001, f.RowNumber); Assert.Contains("Invalid email", f.Reason); });

            // Verify DB persistence: 995 rows stored, BCrypt cost 10 hashes, never plain password
            var storedByCode = await db.Suppliers
                .AsNoTracking()
                .ToDictionaryAsync(s => s.SupplierCode, s => s.PasswordHash);

            Assert.Equal(995, storedByCode.Count);

            var allLogs = string.Join("\n", logger.Messages);
            foreach (var cred in summary.Created)
            {
                Assert.False(string.IsNullOrWhiteSpace(cred.TemporaryPassword));
                Assert.True(storedByCode.TryGetValue(cred.SupplierCode, out var storedHash));
                Assert.NotEqual(cred.TemporaryPassword, storedHash);
                Assert.Matches(@"^\$2[aby]\$10\$", storedHash);
                Assert.DoesNotContain(cred.TemporaryPassword, allLogs, StringComparison.Ordinal);
            }

            // Spot-check BCrypt verification on first, middle, and last rows
            foreach (var sample in new[] { summary.Created[0], summary.Created[497], summary.Created[^1] })
            {
                Assert.True(BCrypt.Net.BCrypt.Verify(sample.TemporaryPassword, storedByCode[sample.SupplierCode]));
            }
        }

        [Fact]
        public async Task TempPasswordBcryptCost_ConfigSetting_IsAppliedToGeneratedTempPasswords()
        {
            await using var db = CreateInMemoryDb();

            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["SupplierPortal:TempPasswordBcryptCost"] = "8",
                    ["SupplierPortal:TempPasswordExpiryDays"] = "7"
                })
                .Build();

            var service = new SupplierAccountService(db, config, new CapturingLogger<SupplierAccountService>());
            var created = await service.CreateAsync("COST-01", "Cost Test Co", "cost@example.ae");

            var storedHash = await db.Suppliers
                .AsNoTracking()
                .Where(s => s.SupplierCode == "COST-01")
                .Select(s => s.PasswordHash)
                .FirstAsync();

            Assert.Matches(@"^\$2[aby]\$08\$", storedHash);
            Assert.True(BCrypt.Net.BCrypt.Verify(created.TemporaryPassword, storedHash));
        }
    }
}
