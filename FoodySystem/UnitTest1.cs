using FoodyTests.DTOs;
using NUnit.Framework;
using RestSharp;
using RestSharp.Authenticators;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace FoodyTests.Tests
{
    public class BaseFoodyTest
    {
        protected const string BaseUrl = "http://144.91.123.158:81/api/";
        protected RestClient Client = null!;
        private static string _accessToken = string.Empty;

        [OneTimeSetUp]
        public void GlobalSetup()
        {
            var authClient = new RestClient(BaseUrl);
            var authRequest = new RestRequest("User/Authentication", Method.Post);
            authRequest.AddJsonBody(new
            {
                userName = Environment.GetEnvironmentVariable("YOUR_USERNAME") ?? "asdasd1",
                password = Environment.GetEnvironmentVariable("YOUR_PASSWORD") ?? "asdasd1"
            });

            var authResponse = authClient.Execute<AuthResponse>(authRequest);
            if (authResponse.StatusCode != HttpStatusCode.OK || string.IsNullOrWhiteSpace(authResponse.Data?.AccessToken))
            {
                Assert.Fail($"Authentication failed. Status: {authResponse.StatusCode}, Content: {authResponse.Content}");
            }

            _accessToken = authResponse.Data.AccessToken;
            var options = new RestClientOptions(BaseUrl)
            {
                Authenticator = new JwtAuthenticator(_accessToken)
            };
            Client = new RestClient(options);
        }

        [OneTimeTearDown]
        public void GlobalTeardown()
        {
            Client?.Dispose();
        }

        private sealed class AuthResponse
        {
            [JsonPropertyName("accessToken")]
            public string? AccessToken { get; set; }
        }
    }

    [TestFixture]
    public class FoodyApiTests : BaseFoodyTest
    {
        private static string? _createdFoodId;
        private static string _initialFoodName = string.Empty;
        private static string _updatedFoodName = string.Empty;

        [Test, Order(1)]
        public void CreateFood_WithRequiredFields_ShouldReturnCreated()
        {
            _initialFoodName = $"TestDish_{Guid.NewGuid():N}"[..20];
            var food = new FoodDTO
            {
                Name = _initialFoodName,
                Description = "Delicious test dish description",
                Url = ""
            };
            var request = new RestRequest("Food/Create", Method.Post);
            request.AddJsonBody(food);

            var response = Client.Execute<ApiResponseDTO>(request);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));
            Assert.That(response.Data, Is.Not.Null);
            Assert.That(response.Data!.FoodId, Is.Not.Null.And.Not.Empty);
            _createdFoodId = response.Data.FoodId;
        }

        [Test, Order(2)]
        public void EditFoodTitle_ExistingFood_ShouldReturnOk()
        {
            Assert.That(_createdFoodId, Is.Not.Null.And.Not.Empty, "FoodId should be set by the create test.");
            _updatedFoodName = $"EditedDish_{Guid.NewGuid():N}"[..20];
            var patchBody = new[]
            {
                new
                {
                    path = "/name",
                    op = "replace",
                    value = _updatedFoodName
                }
            };
            var request = new RestRequest($"Food/Edit/{_createdFoodId}", Method.Patch);
            request.AddJsonBody(patchBody);

            var response = Client.Execute<ApiResponseDTO>(request);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(response.Data?.Msg, Is.EqualTo("Successfully edited"));
        }

        [Test, Order(3)]
        public void GetAllFoods_ShouldReturnNonEmptyList()
        {
            var request = new RestRequest("Food/All", Method.Get);

            var response = Client.Execute(request);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(response.Content, Is.Not.Null.And.Not.Empty);
            using var doc = JsonDocument.Parse(response.Content!);
            Assert.That(doc.RootElement.ValueKind, Is.EqualTo(JsonValueKind.Array));
            Assert.That(doc.RootElement.GetArrayLength(), Is.GreaterThan(0));
        }

        [Test, Order(4)]
        public void DeleteFood_ExistingFood_ShouldReturnOk()
        {
            Assert.That(_createdFoodId, Is.Not.Null.And.Not.Empty, "FoodId should be available for deletion.");
            var request = new RestRequest($"Food/Delete/{_createdFoodId}", Method.Delete);

            var response = Client.Execute<ApiResponseDTO>(request);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(response.Data?.Msg, Is.EqualTo("Deleted successfully!"));
        }

        [Test, Order(5)]
        public void CreateFood_WithoutRequiredFields_ShouldReturnBadRequest()
        {
            var invalidFood = new
            {
                url = ""
            };
            var request = new RestRequest("Food/Create", Method.Post);
            request.AddJsonBody(invalidFood);

            var response = Client.Execute<ApiResponseDTO>(request);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        }

        [Test, Order(6)]
        public void EditFood_NonExistingId_ShouldReturnNotFound()
        {
            const string nonExistingId = "00000000-0000-0000-0000-000000000000";
            var patchBody = new[]
            {
                new
                {
                    path = "/name",
                    op = "replace",
                    value = "NonExistingName"
                }
            };
            var request = new RestRequest($"Food/Edit/{nonExistingId}", Method.Patch);
            request.AddJsonBody(patchBody);

            var response = Client.Execute<ApiResponseDTO>(request);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(response.Data?.Msg, Is.EqualTo("No food revues..."));
        }

        [Test, Order(7)]
        public void DeleteFood_NonExistingId_ShouldReturnNotFound()
        {
            const string nonExistingId = "00000000-0000-0000-0000-000000000000";
            var request = new RestRequest($"Food/Delete/{nonExistingId}", Method.Delete);

            var response = Client.Execute<ApiResponseDTO>(request);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(response.Data?.Msg, Is.EqualTo("No food revues..."));
        }
    }
}