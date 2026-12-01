using System;
using System.Linq;
using CatalogAPI.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace IntegrationTests.Fixtures
{
    public class CustomWebApplicationFactory : WebApplicationFactory<Program>
    {
        // Base SQL Server dediee EXCLUSIVEMENT aux tests
        public static readonly string TestConnectionString =
    Environment.GetEnvironmentVariable("TEST_CONNECTION_STRING")
    ?? "Server=(localdb)\\mssqllocaldb;Database=CatalogDB_Test;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True";

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureServices(services =>
            {
                // 1. Supprimer TOUTE la configuration DbContext initiale (CatalogDB)
                var toRemove = services.Where(d =>
                        d.ServiceType == typeof(DbContextOptions<CatalogDbContext>) ||
                        d.ServiceType == typeof(CatalogDbContext) ||
                        (d.ServiceType.IsGenericType &&
                         d.ServiceType.FullName!.Contains("IDbContextOptionsConfiguration") &&
                         d.ServiceType.GenericTypeArguments[0] == typeof(CatalogDbContext)))
                    .ToList();

                foreach (var d in toRemove)
                    services.Remove(d);

                // 2. Re-enregistrer le DbContext vers CatalogDB_Test
                services.AddDbContext<CatalogDbContext>(options =>
                    options.UseSqlServer(TestConnectionString));
            });
        }

        // 3. Creation / migration de CatalogDB_Test une fois l'hote construit
        protected override IHost CreateHost(IHostBuilder builder)
        {
            var host = base.CreateHost(builder);

            using var scope = host.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();

            // Migrations s'il y en a, sinon creation directe du schema
            if (db.Database.GetMigrations().Any())
                db.Database.Migrate();
            else
                db.Database.EnsureCreated();

            return host;
        }
    }
}
