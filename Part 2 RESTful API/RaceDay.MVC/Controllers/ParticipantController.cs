using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RaceDay.MVC.Services;
using System.Text.Json;

namespace RaceDay.MVC.Controllers
{
    [Authorize(Roles = "Participant")]
    public class ParticipantController : Controller
    {
        private readonly EnrolmentApiService _enrolmentService;
        private readonly ILogger<ParticipantController> _logger;

        public ParticipantController(
            EnrolmentApiService enrolmentService,
            ILogger<ParticipantController> logger)
        {
            _enrolmentService = enrolmentService;
            _logger = logger;
        }

        // Participant dashboard
        public IActionResult Index()
        {
            ViewBag.Message =
                "Welcome to your RACEDAY Participant Dashboard!";

            return View();
        }

        // Retrieve participant enrolment history
        [HttpGet]
        public async Task<IActionResult> MyEnrolments()
        {
            string? accessToken =
                HttpContext.Session.GetString("AccessToken");

            if (string.IsNullOrWhiteSpace(accessToken))
            {
                TempData["ErrorMessage"] =
                    "Your session has expired. Please log in again.";

                return RedirectToAction("Login", "Account");
            }

            try
            {
                var enrolments =
                    await _enrolmentService
                        .GetMyEnrolmentsAsync(accessToken);

                return View(enrolments);
            }
            catch (HttpRequestException ex)
            {
                _logger.LogError(ex,
                    "Unable to retrieve participant enrolments.");

                ViewBag.ErrorMessage =
                    "Your enrolments are temporarily unavailable.";
            }
            catch (JsonException ex)
            {
                _logger.LogError(ex,
                    "Invalid enrolment data received from the API.");

                ViewBag.ErrorMessage =
                    "Your enrolment information could not be loaded.";
            }

            return View(new List<JsonElement>());
        }

        // Display the Participant's personal race results.
        [HttpGet]
        public async Task<IActionResult> MyResults(
            [FromServices] ResultsApiService resultsService)
        {
            var accessToken =
                HttpContext.Session.GetString("AccessToken");

            if (string.IsNullOrWhiteSpace(accessToken))
            {
                TempData["ErrorMessage"] =
                    "Your session has expired. Please log in again.";

                return RedirectToAction("Login", "Account");
            }

            try
            {
                var results = await resultsService
                    .GetMyResultsAsync(accessToken);

                return View(results);
            }
            catch (HttpRequestException ex) when (
                ex.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            {
                return RedirectToAction("Login", "Account");
            }
            catch (HttpRequestException ex) when (
                ex.StatusCode == System.Net.HttpStatusCode.Forbidden)
            {
                return Forbid();
            }
            catch (HttpRequestException)
            {
                ViewBag.ErrorMessage =
                    "Your race results are temporarily unavailable.";

                return View(new List<JsonElement>());
            }
            catch (JsonException)
            {
                ViewBag.ErrorMessage =
                    "Your race results could not be loaded.";

                return View(new List<JsonElement>());
            }
        }
    }
}