using System.Collections.Generic;
using System.Data.Common;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using CatalogAPI.Models;
using IntegrationTests.Fixtures;
using Microsoft.Data.SqlClient;
using Respawn;
using Respawn.Graph;
using Xunit;

namespace IntegrationTests
{
    public class CatalogIntegrationTests :
        IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
    {
        private readonly HttpClient _client;
        private readonly CustomWebApplicationFactory _factory;
        private DbConnection _dbConnection = default!;
        private Respawner _respawner = default!;

        public CatalogIntegrationTests(CustomWebApplicationFactory factory)
        {
            _factory = factory;
            _client = factory.CreateClient();
        }

        // Execute AVANT chaque test
        public async Task InitializeAsync()
        {
            _dbConnection = new SqlConnection(CustomWebApplicationFactory.TestConnectionString);
            await _dbConnection.OpenAsync();

            _respawner = await Respawner.CreateAsync(_dbConnection, new RespawnerOptions
            {
                TablesToIgnore = new Table[] { "__EFMigrationsHistory" },
                DbAdapter = DbAdapter.SqlServer
            });

            await _respawner.ResetAsync(_dbConnection); // <- a desactiver pour la preuve (Partie 6.2)
        }

        // Execute APRES chaque test
        public async Task DisposeAsync()
        {
            await _dbConnection.CloseAsync();
            await _dbConnection.DisposeAsync();
        }

        [Fact]
        public async Task CreateProduct_ValidPayload_InsertsInSqlServerAndReturnsCreated()
        {
            var newProduct = new Product { Name = "Clavier Mecanique", Price = 129.500m };

            var response = await _client.PostAsJsonAsync("/api/CatalogDb/create", newProduct);

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            Assert.NotNull(response.Headers.Location);

            var createdProduct = await response.Content.ReadFromJsonAsync<Product>();
            Assert.NotNull(createdProduct);
            Assert.True(createdProduct.Id > 0, "L'Id doit etre genere par SQL Server.");
            Assert.Equal("Clavier Mecanique", createdProduct.Name);

            var getResponse = await _client.GetAsync($"/api/CatalogDb/get-by-id/{createdProduct.Id}");
            Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);

            var fetchedProduct = await getResponse.Content.ReadFromJsonAsync<Product>();
            Assert.NotNull(fetchedProduct);
            Assert.Equal(129.500m, fetchedProduct.Price);
        }

        [Fact]
        public async Task Product_Lifecycle_CrudFlow_Succeeds()
        {
            // 1. CREATE
            var product = new Product { Name = "Souris Pro", Price = 75.000m };
            var postResponse = await _client.PostAsJsonAsync("/api/CatalogDb/create", product);
            var created = await postResponse.Content.ReadFromJsonAsync<Product>();
            Assert.NotNull(created);

            // 2. UPDATE
            created.Name = "Souris Pro V2";
            created.Price = 85.000m;
            var putResponse = await _client.PutAsJsonAsync($"/api/CatalogDb/edit/{created.Id}", created);
            Assert.Equal(HttpStatusCode.NoContent, putResponse.StatusCode);

            // 3. READ
            var getResponse = await _client.GetAsync($"/api/CatalogDb/get-by-id/{created.Id}");
            var updated = await getResponse.Content.ReadFromJsonAsync<Product>();
            Assert.NotNull(updated);
            Assert.Equal("Souris Pro V2", updated.Name);
            Assert.Equal(85.000m, updated.Price);

            // 4. DELETE
            var deleteResponse = await _client.DeleteAsync($"/api/CatalogDb/delete/{created.Id}");
            Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

            // 5. VERIFY DELETION
            var verifyResponse = await _client.GetAsync($"/api/CatalogDb/get-by-id/{created.Id}");
            Assert.Equal(HttpStatusCode.NotFound, verifyResponse.StatusCode);
        }

        [Fact]
        public async Task CreateProduct_NameExceedingMaxLength_TriggersValidationError()
        {
            var invalidProduct = new Product
            {
                Name = "Ce nom de produit depasse largement trente caracteres",
                Price = 50.000m
            };

            var response = await _client.PostAsJsonAsync("/api/CatalogDb/create", invalidProduct);

            Assert.False(response.IsSuccessStatusCode,
                "SQL Server ou le modele aurait du rejeter un nom de plus de 30 caracteres.");
        }

        [Fact]
        public async Task FilterByPrice_ValidPriceAndOp_TranslatesToSqlAndReturnsCorrectCount()
        {
            await _client.PostAsJsonAsync("/api/CatalogDb/create", new Product { Name = "Ecran 24", Price = 400m });
            await _client.PostAsJsonAsync("/api/CatalogDb/create", new Product { Name = "Ecran 27", Price = 700m });
            await _client.PostAsJsonAsync("/api/CatalogDb/create", new Product { Name = "Ecran 32", Price = 1200m });

            var response = await _client.GetAsync("/api/CatalogDb/filter-by-price?price=600&op=sup");

            response.EnsureSuccessStatusCode();
            var products = await response.Content.ReadFromJsonAsync<List<Product>>();
            Assert.NotNull(products);
            Assert.Equal(2, products.Count);
        }

        // Partie 6.3 : test d'erreur HTTP
        [Fact]
        public async Task EditProduct_UrlIdDifferentFromBodyId_ReturnsBadRequest()
        {
            var postResponse = await _client.PostAsJsonAsync("/api/CatalogDb/create",
                new Product { Name = "Casque", Price = 99m });
            var created = await postResponse.Content.ReadFromJsonAsync<Product>();
            Assert.NotNull(created);

            // L'id dans l'URL est different de celui du corps JSON
            var body = new Product { Id = created.Id + 1, Name = "Casque", Price = 99m };
            var putResponse = await _client.PutAsJsonAsync($"/api/CatalogDb/edit/{created.Id}", body);

            Assert.Equal(HttpStatusCode.BadRequest, putResponse.StatusCode);
        }
    }
}
