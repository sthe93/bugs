using Microsoft.Extensions.Options;
using Newtonsoft.Json;
using System;
using System.Net.Http;
using System.Threading.Tasks;
using UDCG.Application.Common;

namespace UCDG.Infrastructure.ExternalServices
{
    public class IntegrationCircleService : IIntegrationCircleService
    {
        private readonly ApiIntegrationCircleModel _apiSettings;
        private readonly IHttpClientFactory _httpClientFactory;
        private string _authToken;
        private DateTime _tokenExpiry;

        public IntegrationCircleService(IOptions<ApiIntegrationCircleModel> apiSettings, IHttpClientFactory httpClientFactory)
        {
            _apiSettings = apiSettings.Value;
            _httpClientFactory = httpClientFactory;
        }

        public async Task<StaffBioResponse> GetStaffInformationWithStaffNum(string staffNum)
        {
            try
            {
                await EnsureAuthenticated();

                using var client = _httpClientFactory.CreateClient();
                client.DefaultRequestHeaders.Add("Authorization", $"Bearer {_authToken}");

                var response = await client.GetAsync($"{_apiSettings.BaseUrl}get-employee-Bio/employee-number/{staffNum}");

                if (response.IsSuccessStatusCode)
                {
                    var json = await response.Content.ReadAsStringAsync();
                    return JsonConvert.DeserializeObject<StaffBioResponse>(json);
                }

                return null;
            }
            catch (Exception ex)
            {

                return null;
            }
        }

        private async Task EnsureAuthenticated()
        {
            if (!string.IsNullOrEmpty(_authToken) && _tokenExpiry > DateTime.Now)
                return;

            using var client = _httpClientFactory.CreateClient();

            var loginData = new
            {
                Username = _apiSettings.Username,
                Password = _apiSettings.Password
            };

            var content = new StringContent(JsonConvert.SerializeObject(loginData), System.Text.Encoding.UTF8, "application/json");
            var response = await client.PostAsync(_apiSettings.AuthUrl, content);

            if (response.IsSuccessStatusCode)
            {
                var json = await response.Content.ReadAsStringAsync();
                var authResponse = JsonConvert.DeserializeObject<AuthResponse>(json);
                _authToken = authResponse.tokenString;
                _tokenExpiry = DateTime.Now.AddHours(23);
            }
        }
    }

    public class AuthResponse
    {
        public string tokenString { get; set; }
    }
}