using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace RaceDay.MVC.Services
{
    public class EnrolmentApiService
    {
        private readonly HttpClient _httpClient;

        public EnrolmentApiService(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        // Retrieve participant enrolment history.
        public async Task<List<JsonElement>> GetMyEnrolmentsAsync(
            string accessToken)
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Get,
                "api/enrolments/my-enrolments");

            request.Headers.Authorization =
                new AuthenticationHeaderValue("Bearer", accessToken);

            using var response = await _httpClient.SendAsync(request);

            response.EnsureSuccessStatusCode();

            var enrolments = await response.Content
                .ReadFromJsonAsync<List<JsonElement>>();

            return enrolments ?? new List<JsonElement>();
        }

        // Create a new participant enrolment.
        public async Task<string> CreateEnrolmentAsync(
            int eventCategoryId,
            string accessToken)
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                "api/enrolments");

            request.Headers.Authorization =
                new AuthenticationHeaderValue("Bearer", accessToken);

            request.Content = JsonContent.Create(new
            {
                EventCategoryID = eventCategoryId
            });

            using var response = await _httpClient.SendAsync(request);

            using var document = JsonDocument.Parse(
                await response.Content.ReadAsStringAsync());

            var result = document.RootElement;

            string message = result.TryGetProperty(
                "message", out var messageElement)
                ? messageElement.GetString() ?? "Unknown response."
                : "The enrolment request could not be completed.";

            if (response.StatusCode == HttpStatusCode.Created)
            {
                string confirmationCode = result.TryGetProperty(
                    "confirmationCode", out var confirmationElement)
                    ? confirmationElement.GetString() ?? ""
                    : "";

                return confirmationCode;
            }

            throw new InvalidOperationException(message);
        }

        // Cancel an existing participant enrolment.
        public async Task<string> CancelEnrolmentAsync(
            int enrolmentId,
            string accessToken)
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Put,
                $"api/enrolments/{enrolmentId}/cancel");

            request.Headers.Authorization =
                new AuthenticationHeaderValue("Bearer", accessToken);

            using var response = await _httpClient.SendAsync(request);

            string responseBody =
                await response.Content.ReadAsStringAsync();

            string message = response.IsSuccessStatusCode
                ? "Your enrolment has been cancelled successfully."
                : "The enrolment could not be cancelled.";

            if (!string.IsNullOrWhiteSpace(responseBody))
            {
                try
                {
                    using var document =
                        JsonDocument.Parse(responseBody);

                    if (document.RootElement.ValueKind ==
                        JsonValueKind.Object &&
                        document.RootElement.TryGetProperty(
                            "message", out var messageElement))
                    {
                        message = messageElement.GetString()
                            ?? message;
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

        // Retrieve enrolment statistics for an event.
        public async Task<JsonElement> GetEventEnrolmentCountAsync(
            int eventId)
        {
            using var response = await _httpClient.GetAsync(
                $"api/enrolments/event/{eventId}/count");

            response.EnsureSuccessStatusCode();

            return await response.Content
                .ReadFromJsonAsync<JsonElement>();
        }

        // Retrieve participants enrolled in an organiser's event.
        public async Task<JsonElement> GetEventParticipantsAsync(
            int eventId,
            string accessToken)
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Get,
                $"api/enrolments/event/{eventId}/participants");

            request.Headers.Authorization =
                new AuthenticationHeaderValue("Bearer", accessToken);

            using var response = await _httpClient.SendAsync(request);

            response.EnsureSuccessStatusCode();

            return await response.Content
                .ReadFromJsonAsync<JsonElement>();
        }
    }
}