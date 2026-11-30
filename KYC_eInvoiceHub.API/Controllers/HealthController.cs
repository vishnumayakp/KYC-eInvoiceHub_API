using KYC_eInvoiceHub.DataAccess.Context;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KYC_eInvoiceHub.API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class HealthController : ControllerBase
    {
        private readonly AppDbContext _dbContext;
        private readonly ILogger<HealthController> _logger;

        public HealthController(AppDbContext dbContext, ILogger<HealthController> logger)
        {
            _dbContext = dbContext;
            _logger = logger;
        }

        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> Get(CancellationToken cancellationToken)
        {
            var databaseStatus = "Unreachable";
            var tablesCreated = false;

            try
            {
                var canConnect = await _dbContext.Database.CanConnectAsync(cancellationToken);
                if (canConnect)
                {
                    databaseStatus = "Connected";
                    var appliedMigrations = await _dbContext.Database.GetAppliedMigrationsAsync(cancellationToken);
                    tablesCreated = appliedMigrations.Any();
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Database health check failed.");
            }

            return Ok(new
            {
                status = "Healthy",
                database = databaseStatus,
                tablesCreated
            });
        }
    }
}
