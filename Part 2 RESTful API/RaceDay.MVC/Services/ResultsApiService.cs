using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace RaceDay.MVC.Services
{
    public class ResultsApiService
    {
        private readonly HttpClient _httpClient;

        public ResultsApiService(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        // Retrieve the logged-in Participant's race results.
        public async Task<List<JsonElement>> GetMyResultsAsync(
            string accessToken)
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Get,
                "api/results/my-results");

            request.Headers.Authorization =
                new AuthenticationHeaderValue(
                    "Bearer", accessToken);

            using var response =
                await _httpClient.SendAsync(request);

            response.EnsureSuccessStatusCode();

            return await response.Content
                .ReadFromJsonAsync<List<JsonElement>>()
                ?? new List<JsonElement>();
        }

        // Retrieve public race results for an event.
        public async Task<List<JsonElement>> GetEventResultsAsync(
            int eventId)
        {
            using var response = await _httpClient.GetAsync(
                $"api/results/event/{eventId}");

            response.EnsureSuccessStatusCode();

            return await response.Content
                .ReadFromJsonAsync<List<JsonElement>>()
                ?? new List<JsonElement>();
        }

        // Retrieve participants and results for an Organiser's event.
        public async Task<JsonElement> GetOrganiserResultsAsync(
            int eventId,
            string accessToken)
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Get,
                $"api/results/organiser/event/{eventId}");

            request.Headers.Authorization =
                new AuthenticationHeaderValue(
                    "Bearer", accessToken);

            using var response =
                await _httpClient.SendAsync(request);

            response.EnsureSuccessStatusCode();

            return await response.Content
                .ReadFromJsonAsync<JsonElement>();
        }

        // Retrieve an individual result for editing.
        public async Task<JsonElement> GetResultByIdAsync(
            int resultId,
            string accessToken)
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Get,
                $"api/results/{resultId}");

            request.Headers.Authorization =
                new AuthenticationHeaderValue(
                    "Bearer", accessToken);

            using var response =
                await _httpClient.SendAsync(request);

            response.EnsureSuccessStatusCode();

            return await response.Content
                .ReadFromJsonAsync<JsonElement>();
        }

        // Capture a new race result.
        public async Task<string> CreateResultAsync(
            object resultData,
            string accessToken)
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                "api/results");

            request.Headers.Authorization =
                new AuthenticationHeaderValue(
                    "Bearer", accessToken);

            request.Content = JsonContent.Create(resultData);

            using var response =
                await _httpClient.SendAsync(request);

            return await ReadResultResponseAsync(response);
        }

        // Update an existing race result.
        public async Task<string> UpdateResultAsync(
            int resultId,
            object resultData,
            string accessToken)
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Put,
                $"api/results/{resultId}");

            request.Headers.Authorization =
                new AuthenticationHeaderValue(
                    "Bearer", accessToken);

            request.Content = JsonContent.Create(resultData);

            using var response =
                await _httpClient.SendAsync(request);

            return await ReadResultResponseAsync(response);
        }

        // Extract success and error messages from the API.
        private static async Task<string> ReadResultResponseAsync(
            HttpResponseMessage response)
        {
            var content =
                await response.Content.ReadAsStringAsync();

            string message = response.IsSuccessStatusCode
                ? "Race result saved successfully."
                : "The race result could not be saved.";

            if (!string.IsNullOrWhiteSpace(content))
            {
                try
                {
                    using var document =
                        JsonDocument.Parse(content);

                    if (document.RootElement.ValueKind ==
                        JsonValueKind.Object)
                    {
                        if (document.RootElement.TryGetProperty(
                            "message", out var messageElement) &&
                            messageElement.ValueKind ==
                            JsonValueKind.String)
                        {
                            message =
                                messageElement.GetString()
                                ?? message;
                        }
                        else if (
                            document.RootElement.TryGetProperty(
                                "errors", out var errorsElement) &&
                            errorsElement.ValueKind ==
                            JsonValueKind.Object)
                        {
                            var errors = new List<string>();

                            foreach (var property in
                                errorsElement.EnumerateObject())
                            {
                                if (property.Value.ValueKind ==
                                    JsonValueKind.Array)
                                {
                                    foreach (var error in
                                        property.Value.EnumerateArray())
                                    {
                                        if (error.ValueKind ==
                                            JsonValueKind.String)
                                        {
                                            errors.Add(
                                                error.GetString()
                                                ?? string.Empty);
                                        }
                                    }
                                }
                            }

                            if (errors.Count > 0)
                            {
                                message = string.Join(" ", errors);
                            }
                        }
                    }
                }
                catch (JsonException)
                {
                    // Retain the default response message.
                }
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new InvalidOperationException(message);
            }

            return message;
        }
    }
}