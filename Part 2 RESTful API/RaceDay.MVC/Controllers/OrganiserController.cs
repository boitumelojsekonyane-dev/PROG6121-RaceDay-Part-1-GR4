
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using RaceDay.MVC.Models;
using RaceDay.MVC.Services;
using System.Text.Json;

namespace RaceDay.MVC.Controllers
{
    [Authorize(Roles = "Organiser")]
    public class OrganiserController : Controller
    {
        private readonly EventApiService _eventService;

        public OrganiserController(EventApiService eventService)
        {
            _eventService = eventService;
        }

        // Organiser Dashboard


        public async Task<IActionResult> Index()
        {
            ViewBag.Message =
                "Welcome to your RACEDAY Organiser Dashboard!";

            var token = HttpContext.Session.GetString("AccessToken");

            if (string.IsNullOrWhiteSpace(token))
                return RedirectToAction("Login", "Account");

            var adminIdClaim = User.FindFirst("adminId")?.Value;

            if (!int.TryParse(adminIdClaim, out int adminId))
                return Forbid();

            try
            {
                var events = await _eventService.GetEventsAsync();

                var ownedEvents = new List<JsonElement>();

                foreach (var raceEvent in events)
                {
                    int eventId = raceEvent
                        .GetProperty("eventID").GetInt32();

                    var details = await _eventService
                        .GetEventByIdAsync(eventId);

                    if (details.HasValue &&
                        details.Value.GetProperty("adminID")
                            .GetInt32() == adminId)
                    {
                        ownedEvents.Add(raceEvent);
                    }
                }

                ViewBag.Events = ownedEvents;
            }
            catch (HttpRequestException)
            {
                ViewBag.Events = new List<JsonElement>();

                TempData["ErrorMessage"] =
                    "Unable to load your events at the moment.";
            }

            return View();
        }


        // Display the Create Event form.
        [HttpGet]
        public async Task<IActionResult> CreateEvent()
        {
            try
            {
                await LoadEventTypesAsync();
                return View(new CreateEventViewModel());
            }
            catch (HttpRequestException)
            {
                TempData["ErrorMessage"] =
                    "Event types are temporarily unavailable.";

                return RedirectToAction(nameof(Index));
            }
        }

        // Submit a new event and optionally upload its cover image.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateEvent(
            CreateEventViewModel model)
        {
            // Validate the optional cover image.
            if (model.EventImage != null)
            {
                var allowedExtensions = new[]
                {
            ".jpg", ".jpeg", ".png", ".webp"
        };

                var allowedTypes = new[]
                {
            "image/jpeg", "image/png", "image/webp"
        };

                var extension = Path.GetExtension(
                    model.EventImage.FileName).ToLowerInvariant();

                if (!allowedExtensions.Contains(extension) ||
                    !allowedTypes.Contains(
                        model.EventImage.ContentType.ToLowerInvariant()))
                {
                    ModelState.AddModelError(
                        nameof(model.EventImage),
                        "Only JPG, PNG and WebP images are allowed.");
                }

                if (model.EventImage.Length == 0 ||
                    model.EventImage.Length > 5 * 1024 * 1024)
                {
                    ModelState.AddModelError(
                        nameof(model.EventImage),
                        "Please select a valid image no larger than 5 MB.");
                }
            }

            if (!ModelState.IsValid)
            {
                await LoadEventTypesAsync();
                return View(model);
            }

            var token = HttpContext.Session.GetString("AccessToken");

            if (string.IsNullOrWhiteSpace(token))
            {
                return RedirectToAction("Login", "Account");
            }

            bool eventCreated = false;

            try
            {
                // Send event details without the image file.
                var eventData = new
                {
                    model.EventTypeID,
                    model.Title,
                    model.Description,
                    model.EventDate,
                    model.StartTime,
                    model.Location,
                    model.DistanceKm,
                    model.RegistrationOpens,
                    model.RegistrationCloses,
                    model.EntryFee
                };

                using var response =
                    await _eventService.CreateEventAsync(
                        eventData, token);

                if (!response.IsSuccessStatusCode)
                {
                    var error =
                        await response.Content.ReadAsStringAsync();

                    ModelState.AddModelError(
                        "",
                        $"Event creation failed: {error}");

                    await LoadEventTypesAsync();
                    return View(model);
                }

                eventCreated = true;

                // An image is optional.
                if (model.EventImage == null)
                {
                    TempData["SuccessMessage"] =
                        "Event created successfully!";

                    return RedirectToAction(nameof(Index));
                }

                // Retrieve the newly created event ID.
                var eventJson =
                    await response.Content.ReadAsStringAsync();

                using var eventDocument =
                    JsonDocument.Parse(eventJson);

                if (!eventDocument.RootElement.TryGetProperty(
                        "eventID", out var eventIdProperty) ||
                    !eventIdProperty.TryGetInt32(out int eventId))
                {
                    TempData["ErrorMessage"] =
                        "Event created, but its ID could not be retrieved.";

                    return RedirectToAction(nameof(Index));
                }

                // Upload the image to Azure Blob Storage.
                using var uploadResponse =
                    await _eventService.UploadEventImageAsync(
                        model.EventImage, token);

                if (!uploadResponse.IsSuccessStatusCode)
                {
                    var uploadError =
                        await uploadResponse.Content.ReadAsStringAsync();

                    TempData["ErrorMessage"] =
                        $"Event created, but image upload failed " +
                        $"(HTTP {(int)uploadResponse.StatusCode}): " +
                        uploadError;

                    return RedirectToAction(nameof(Index));
                }

                // Retrieve the uploaded blob name.
                var uploadJson =
                    await uploadResponse.Content.ReadAsStringAsync();

                using var uploadDocument =
                    JsonDocument.Parse(uploadJson);

                if (!uploadDocument.RootElement.TryGetProperty(
                        "blobName", out var blobProperty) ||
                    blobProperty.ValueKind != JsonValueKind.String)
                {
                    TempData["ErrorMessage"] =
                        "Event created, but the image name could not be retrieved.";

                    return RedirectToAction(nameof(Index));
                }

                var blobName = blobProperty.GetString();

                if (string.IsNullOrWhiteSpace(blobName))
                {
                    TempData["ErrorMessage"] =
                        "Event created, but the image name is missing.";

                    return RedirectToAction(nameof(Index));
                }

                // Link the uploaded image to the event.
                using var linkResponse =
                    await _eventService.UpdateEventImageAsync(
                        eventId, blobName, token);

                if (!linkResponse.IsSuccessStatusCode)
                {
                    var linkError =
                        await linkResponse.Content.ReadAsStringAsync();

                    TempData["ErrorMessage"] =
                        $"Event created, but image linking failed " +
                        $"(HTTP {(int)linkResponse.StatusCode}): " +
                        linkError;

                    return RedirectToAction(nameof(Index));
                }

                TempData["SuccessMessage"] =
                    "Event created and cover image uploaded successfully!";

                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex) when (
                ex is HttpRequestException ||
                ex is JsonException ||
                ex is TaskCanceledException)
            {
                if (eventCreated)
                {
                    TempData["ErrorMessage"] =
                        "Event created, but image processing failed: " +
                        ex.Message;

                    return RedirectToAction(nameof(Index));
                }

                ModelState.AddModelError(
                    "",
                    "The event request could not be completed. " +
                    "Check your dashboard before submitting again.");
            }

            await LoadEventTypesAsync();
            return View(model);
        }


        // GET: Organiser/EditEvent/5
        [HttpGet]
        public async Task<IActionResult> EditEvent(int id)
        {
            if (id <= 0)
                return BadRequest();

            var token = HttpContext.Session.GetString("AccessToken");

            if (string.IsNullOrWhiteSpace(token))
                return RedirectToAction("Login", "Account");

            try
            {
                var eventData = await _eventService.GetEventByIdAsync(id);

                if (!eventData.HasValue)
                    return NotFound();

                var e = eventData.Value;

                // Check ownership before displaying the edit form.
                var adminIdClaim = User.FindFirst("adminId")?.Value;

                if (!int.TryParse(adminIdClaim, out var adminId) ||
                    e.GetProperty("adminID").GetInt32() != adminId)
                {
                    return Forbid();
                }

                var model = new EditEventViewModel
                {
                    EventID = e.GetProperty("eventID").GetInt32(),
                    EventTypeID = e.GetProperty("eventTypeID").GetInt32(),
                    Title = e.GetProperty("title").GetString() ?? "",
                    Description = e.GetProperty("description").GetString() ?? "",
                    EventDate = e.GetProperty("eventDate").Deserialize<DateOnly>(),
                    StartTime = e.GetProperty("startTime").Deserialize<TimeOnly>(),
                    Location = e.GetProperty("location").GetString() ?? "",
                    DistanceKm = e.GetProperty("distanceKm").GetDecimal(),
                    RegistrationOpens = e.GetProperty("registrationOpens").Deserialize<DateOnly>(),
                    RegistrationCloses = e.GetProperty("registrationCloses").Deserialize<DateOnly>(),
                    EntryFee = e.GetProperty("entryFee").GetDecimal()
                };

                await LoadEventTypesAsync();

                return View(model);
            }
            catch (HttpRequestException)
            {
                TempData["ErrorMessage"] =
                    "Unable to load event details.";

                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Organiser/EditEvent/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditEvent(
            int id, EditEventViewModel model)
        {
            if (id <= 0 || id != model.EventID)
                return BadRequest();

            var token = HttpContext.Session.GetString("AccessToken");

            if (string.IsNullOrWhiteSpace(token))
                return RedirectToAction("Login", "Account");

            // Validate the optional replacement image.
            if (model.EventImage != null)
            {
                var allowedExtensions = new[]
                {
            ".jpg", ".jpeg", ".png", ".webp"
        };

                var allowedTypes = new[]
                {
            "image/jpeg", "image/png", "image/webp"
        };

                var extension = Path.GetExtension(
                    model.EventImage.FileName).ToLowerInvariant();

                if (!allowedExtensions.Contains(extension) ||
                    !allowedTypes.Contains(
                        model.EventImage.ContentType.ToLowerInvariant()))
                {
                    ModelState.AddModelError(
                        nameof(model.EventImage),
                        "Only JPG, PNG and WebP images are allowed.");
                }

                if (model.EventImage.Length == 0 ||
                    model.EventImage.Length > 5 * 1024 * 1024)
                {
                    ModelState.AddModelError(
                        nameof(model.EventImage),
                        "Please select a valid image no larger than 5 MB.");
                }
            }

            if (!ModelState.IsValid)
            {
                await LoadEventTypesAsync();
                return View(model);
            }

            bool eventUpdated = false;

            try
            {
                // Send event details without the image file.
                var eventData = new
                {
                    model.EventTypeID,
                    model.Title,
                    model.Description,
                    model.EventDate,
                    model.StartTime,
                    model.Location,
                    model.DistanceKm,
                    model.RegistrationOpens,
                    model.RegistrationCloses,
                    model.EntryFee
                };

                using var response =
                    await _eventService.UpdateEventAsync(
                        id, eventData, token);

                if (response.StatusCode ==
                    System.Net.HttpStatusCode.Forbidden)
                {
                    return Forbid();
                }

                if (response.StatusCode ==
                    System.Net.HttpStatusCode.NotFound)
                {
                    return NotFound();
                }

                if (!response.IsSuccessStatusCode)
                {
                    var error =
                        await response.Content.ReadAsStringAsync();

                    ModelState.AddModelError(
                        "",
                        $"Event update failed: {error}");

                    await LoadEventTypesAsync();
                    return View(model);
                }

                eventUpdated = true;

                // Retain the existing image if no new file is selected.
                if (model.EventImage == null)
                {
                    TempData["SuccessMessage"] =
                        "Event updated successfully!";

                    return RedirectToAction(nameof(Index));
                }

                // Upload the replacement image.
                using var uploadResponse =
                    await _eventService.UploadEventImageAsync(
                        model.EventImage, token);

                if (!uploadResponse.IsSuccessStatusCode)
                {
                    var uploadError =
                        await uploadResponse.Content.ReadAsStringAsync();

                    TempData["ErrorMessage"] =
                        $"Event updated, but image upload failed " +
                        $"(HTTP {(int)uploadResponse.StatusCode}): " +
                        uploadError;

                    return RedirectToAction(nameof(Index));
                }

                var uploadJson =
                    await uploadResponse.Content.ReadAsStringAsync();

                using var uploadDocument =
                    JsonDocument.Parse(uploadJson);

                if (!uploadDocument.RootElement.TryGetProperty(
                        "blobName", out var blobProperty) ||
                    blobProperty.ValueKind != JsonValueKind.String)
                {
                    TempData["ErrorMessage"] =
                        "Event updated, but the image name could not be retrieved.";

                    return RedirectToAction(nameof(Index));
                }

                var blobName = blobProperty.GetString();

                if (string.IsNullOrWhiteSpace(blobName))
                {
                    TempData["ErrorMessage"] =
                        "Event updated, but the image name is missing.";

                    return RedirectToAction(nameof(Index));
                }

                // Link the new image to the existing event.
                using var linkResponse =
                    await _eventService.UpdateEventImageAsync(
                        id, blobName, token);

                if (!linkResponse.IsSuccessStatusCode)
                {
                    var linkError =
                        await linkResponse.Content.ReadAsStringAsync();

                    TempData["ErrorMessage"] =
                        $"Event updated, but image linking failed " +
                        $"(HTTP {(int)linkResponse.StatusCode}): " +
                        linkError;

                    return RedirectToAction(nameof(Index));
                }

                TempData["SuccessMessage"] =
                    "Event and cover image updated successfully!";

                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex) when (
                ex is HttpRequestException ||
                ex is JsonException ||
                ex is TaskCanceledException)
            {
                if (eventUpdated)
                {
                    TempData["ErrorMessage"] =
                        "Event updated, but image processing failed: " +
                        ex.Message;

                    return RedirectToAction(nameof(Index));
                }

                ModelState.AddModelError(
                    "",
                    "The event service is temporarily unavailable.");
            }

            await LoadEventTypesAsync();
            return View(model);
        }

        // GET: Organiser/DeleteEvent/5
        [HttpGet]
        public async Task<IActionResult> DeleteEvent(int id)
        {
            if (id <= 0)
                return BadRequest();

            try
            {
                var eventData =
                    await _eventService.GetEventByIdAsync(id);

                if (!eventData.HasValue)
                    return NotFound();

                var e = eventData.Value;

                var adminIdClaim =
                    User.FindFirst("adminId")?.Value;

                if (!int.TryParse(adminIdClaim, out int adminId) ||
                    e.GetProperty("adminID").GetInt32() != adminId)
                {
                    return Forbid();
                }

                ViewBag.EventID = id;
                ViewBag.EventTitle =
                    e.GetProperty("title").GetString();

                return View();
            }
            catch (HttpRequestException)
            {
                TempData["ErrorMessage"] =
                    "Unable to load event details.";

                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Organiser/DeleteEvent/5
        [HttpPost]
        [ActionName("DeleteEvent")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteEventConfirmed(int id)
        {
            if (id <= 0)
                return BadRequest();

            var token =
                HttpContext.Session.GetString("AccessToken");

            if (string.IsNullOrWhiteSpace(token))
                return RedirectToAction("Login", "Account");

            try
            {
                using var response =
                    await _eventService.DeleteEventAsync(id, token);

                if (response.IsSuccessStatusCode)
                {
                    TempData["SuccessMessage"] =
                        "Event deleted successfully!";

                    return RedirectToAction(nameof(Index));
                }

                if (response.StatusCode ==
                    System.Net.HttpStatusCode.Forbidden)
                {
                    return Forbid();
                }

                if (response.StatusCode ==
                    System.Net.HttpStatusCode.NotFound)
                {
                    return NotFound();
                }

                var error =
                    await response.Content.ReadAsStringAsync();

                TempData["ErrorMessage"] =
                    $"Event deletion failed: {error}";
            }
            catch (HttpRequestException)
            {
                TempData["ErrorMessage"] =
                    "The event service is temporarily unavailable.";
            }

            return RedirectToAction(nameof(Index));
        }


        // GET: Organiser/ManageCategories?eventId=5
        [HttpGet]
        public async Task<IActionResult> ManageCategories(int eventId)
        {
            if (eventId <= 0)
                return BadRequest();

            var token =
                HttpContext.Session.GetString("AccessToken");

            if (string.IsNullOrWhiteSpace(token))
                return RedirectToAction("Login", "Account");

            var adminIdClaim = User.FindFirst("adminId")?.Value;

            if (!int.TryParse(adminIdClaim, out int adminId))
                return Forbid();

            try
            {
                var eventData =
                    await _eventService.GetEventByIdAsync(eventId);

                if (!eventData.HasValue)
                    return NotFound();

                var raceEvent = eventData.Value;

                if (raceEvent.GetProperty("adminID")
                    .GetInt32() != adminId)
                {
                    return Forbid();
                }

                var categories =
                    await _eventService.GetEventCategoriesAsync(eventId);

                ViewBag.EventID = eventId;
                ViewBag.EventTitle =
                    raceEvent.GetProperty("title").GetString();

                return View(categories);
            }
            catch (HttpRequestException)
            {
                TempData["ErrorMessage"] =
                    "Unable to load event categories.";

                return RedirectToAction(nameof(Index));
            }
        }


        // GET: Organiser/CreateCategory?eventId=5
        [HttpGet]
        public async Task<IActionResult> CreateCategory(int eventId)
        {
            if (eventId <= 0)
                return BadRequest();

            var token = HttpContext.Session.GetString("AccessToken");

            if (string.IsNullOrWhiteSpace(token))
                return RedirectToAction("Login", "Account");

            var adminIdClaim = User.FindFirst("adminId")?.Value;

            if (!int.TryParse(adminIdClaim, out int adminId))
                return Forbid();

            try
            {
                var eventData =
                    await _eventService.GetEventByIdAsync(eventId);

                if (!eventData.HasValue)
                    return NotFound();

                var raceEvent = eventData.Value;

                if (raceEvent.GetProperty("adminID").GetInt32()
                    != adminId)
                {
                    return Forbid();
                }

                ViewBag.EventTitle =
                    raceEvent.GetProperty("title").GetString();

                return View(new EventCategoryViewModel
                {
                    EventID = eventId
                });
            }
            catch (HttpRequestException)
            {
                TempData["ErrorMessage"] =
                    "Unable to load the selected event.";

                return RedirectToAction(nameof(Index));
            }
        }

        // POST: Organiser/CreateCategory
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateCategory(
            EventCategoryViewModel model)
        {
            if (model.EventID <= 0)
                return BadRequest();

            if (model.MinAge.HasValue &&
                model.MaxAge.HasValue &&
                model.MinAge > model.MaxAge)
            {
                ModelState.AddModelError(
                    nameof(model.MaxAge),
                    "Maximum age cannot be less than minimum age.");
            }

            if (!ModelState.IsValid)
                return View(model);

            var token = HttpContext.Session.GetString("AccessToken");

            if (string.IsNullOrWhiteSpace(token))
                return RedirectToAction("Login", "Account");

            try
            {
                using var response =
                    await _eventService.CreateEventCategoryAsync(
                        model.EventID,
                        new
                        {
                            model.CategoryName,
                            model.Description,
                            model.MinAge,
                            model.MaxAge,
                            model.DistanceKm
                        },
                        token);

                if (response.IsSuccessStatusCode)
                {
                    TempData["SuccessMessage"] =
                        "Event category created successfully!";

                    return RedirectToAction(
                        nameof(ManageCategories),
                        new { eventId = model.EventID });
                }

                if (response.StatusCode ==
                    System.Net.HttpStatusCode.Forbidden)
                    return Forbid();

                if (response.StatusCode ==
                    System.Net.HttpStatusCode.NotFound)
                    return NotFound();

                var error =
                    await response.Content.ReadAsStringAsync();

                ModelState.AddModelError(
                    "",
                    $"Category creation failed: {error}");
            }
            catch (HttpRequestException)
            {
                ModelState.AddModelError(
                    "",
                    "The event service is temporarily unavailable.");
            }

            return View(model);
        }

        // GET: Organiser/EditCategory
        [HttpGet]
        public async Task<IActionResult> EditCategory(
            int eventId, int categoryId)
        {
            if (eventId <= 0 || categoryId <= 0)
                return BadRequest();

            var token = HttpContext.Session.GetString("AccessToken");

            if (string.IsNullOrWhiteSpace(token))
                return RedirectToAction("Login", "Account");

            var adminIdClaim = User.FindFirst("adminId")?.Value;

            if (!int.TryParse(adminIdClaim, out int adminId))
                return Forbid();

            try
            {
                var eventData =
                    await _eventService.GetEventByIdAsync(eventId);

                if (!eventData.HasValue)
                    return NotFound();

                if (eventData.Value.GetProperty("adminID")
                    .GetInt32() != adminId)
                {
                    return Forbid();
                }

                var categoryData =
                    await _eventService.GetEventCategoryByIdAsync(
                        eventId, categoryId);

                if (!categoryData.HasValue)
                    return NotFound();

                var category = categoryData.Value;

                var model = new EventCategoryViewModel
                {
                    EventCategoryID = categoryId,
                    EventID = eventId,

                    CategoryName =
                        category.GetProperty("categoryName")
                            .GetString() ?? "",

                    Description =
                        category.GetProperty("description")
                            .GetString() ?? "",

                    MinAge =
                        category.GetProperty("minAge")
                            .Deserialize<int?>(),

                    MaxAge =
                        category.GetProperty("maxAge")
                            .Deserialize<int?>(),

                    DistanceKm =
                        category.GetProperty("distanceKm")
                            .GetDecimal()
                };

                ViewBag.EventTitle =
                    eventData.Value.GetProperty("title").GetString();

                return View(model);
            }
            catch (HttpRequestException)
            {
                TempData["ErrorMessage"] =
                    "Unable to load the selected category.";

                return RedirectToAction(
                    nameof(ManageCategories),
                    new { eventId });
            }
        }

        // POST: Organiser/EditCategory
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditCategory(
            EventCategoryViewModel model)
        {
            if (model.EventID <= 0 ||
                model.EventCategoryID <= 0)
            {
                return BadRequest();
            }

            var token = HttpContext.Session.GetString("AccessToken");

            if (string.IsNullOrWhiteSpace(token))
                return RedirectToAction("Login", "Account");

            if (model.MinAge.HasValue &&
                model.MaxAge.HasValue &&
                model.MinAge > model.MaxAge)
            {
                ModelState.AddModelError(
                    nameof(model.MaxAge),
                    "Maximum age cannot be less than minimum age.");
            }

            if (!ModelState.IsValid)
                return View(model);

            try
            {
                using var response =
                    await _eventService.UpdateEventCategoryAsync(
                        model.EventID,
                        model.EventCategoryID,
                        new
                        {
                            model.CategoryName,
                            model.Description,
                            model.MinAge,
                            model.MaxAge,
                            model.DistanceKm
                        },
                        token);

                if (response.IsSuccessStatusCode)
                {
                    TempData["SuccessMessage"] =
                        "Event category updated successfully!";

                    return RedirectToAction(
                        nameof(ManageCategories),
                        new { eventId = model.EventID });
                }

                if (response.StatusCode ==
                    System.Net.HttpStatusCode.Forbidden)
                {
                    return Forbid();
                }

                if (response.StatusCode ==
                    System.Net.HttpStatusCode.NotFound)
                {
                    return NotFound();
                }

                var error =
                    await response.Content.ReadAsStringAsync();

                ModelState.AddModelError(
                    "",
                    $"Category update failed: {error}");
            }
            catch (HttpRequestException)
            {
                ModelState.AddModelError(
                    "",
                    "The event service is temporarily unavailable.");
            }

            return View(model);
        }

        // GET: Organiser/DeleteCategory
        [HttpGet]
        public async Task<IActionResult> DeleteCategory(
            int eventId, int categoryId)
        {
            if (eventId <= 0 || categoryId <= 0)
                return BadRequest();

            var token = HttpContext.Session.GetString("AccessToken");

            if (string.IsNullOrWhiteSpace(token))
                return RedirectToAction("Login", "Account");

            var adminIdClaim = User.FindFirst("adminId")?.Value;

            if (!int.TryParse(adminIdClaim, out int adminId))
                return Forbid();

            try
            {
                var eventData =
                    await _eventService.GetEventByIdAsync(eventId);

                if (!eventData.HasValue)
                    return NotFound();

                if (eventData.Value.GetProperty("adminID")
                    .GetInt32() != adminId)
                {
                    return Forbid();
                }

                var categoryData =
                    await _eventService.GetEventCategoryByIdAsync(
                        eventId, categoryId);

                if (!categoryData.HasValue)
                    return NotFound();

                ViewBag.EventID = eventId;
                ViewBag.EventCategoryID = categoryId;

                ViewBag.EventTitle =
                    eventData.Value.GetProperty("title").GetString();

                ViewBag.CategoryName =
                    categoryData.Value.GetProperty("categoryName")
                        .GetString();

                return View();
            }
            catch (HttpRequestException)
            {
                TempData["ErrorMessage"] =
                    "Unable to load the selected category.";

                return RedirectToAction(
                    nameof(ManageCategories),
                    new { eventId });
            }
        }

        // POST: Organiser/DeleteCategory
        [HttpPost]
        [ActionName("DeleteCategory")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteCategoryConfirmed(
            int eventId, int categoryId)
        {
            if (eventId <= 0 || categoryId <= 0)
                return BadRequest();

            var token = HttpContext.Session.GetString("AccessToken");

            if (string.IsNullOrWhiteSpace(token))
                return RedirectToAction("Login", "Account");

            try
            {
                using var response =
                    await _eventService.DeleteEventCategoryAsync(
                        eventId, categoryId, token);

                if (response.IsSuccessStatusCode)
                {
                    TempData["SuccessMessage"] =
                        "Event category deleted successfully!";

                    return RedirectToAction(
                        nameof(ManageCategories),
                        new { eventId });
                }

                if (response.StatusCode ==
                    System.Net.HttpStatusCode.Forbidden)
                {
                    return Forbid();
                }

                if (response.StatusCode ==
                    System.Net.HttpStatusCode.NotFound)
                {
                    return NotFound();
                }

                var error =
                    await response.Content.ReadAsStringAsync();

                TempData["ErrorMessage"] =
                    $"Category deletion failed: {error}";
            }
            catch (HttpRequestException)
            {
                TempData["ErrorMessage"] =
                    "The event service is temporarily unavailable.";
            }

            return RedirectToAction(
                nameof(ManageCategories),
                new { eventId });
        }

        // Display enrolments for an organiser's event.
        [HttpGet]
        public async Task<IActionResult> ManageEnrolments(
            int eventId,
            [FromServices] EnrolmentApiService enrolmentService)
        {
            if (eventId <= 0)
            {
                return BadRequest();
            }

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
                // The API verifies organiser ownership.
                var participants =
                    await enrolmentService.GetEventParticipantsAsync(
                        eventId, accessToken);

                var statistics =
                    await enrolmentService.GetEventEnrolmentCountAsync(
                        eventId);

                var eventDetails =
                    await _eventService.GetEventByIdAsync(eventId);

                if (eventDetails == null)
                {
                    return NotFound();
                }

                ViewBag.EventID = eventId;

                ViewBag.EventTitle =
                    eventDetails.Value.GetProperty("title").GetString();

                ViewBag.EnrolmentStatistics = statistics;

                return View(participants);
            }
            catch (HttpRequestException ex)
                when (ex.StatusCode == System.Net.HttpStatusCode.Forbidden)
            {
                return Forbid();
            }
            catch (HttpRequestException ex)
                when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                TempData["ErrorMessage"] = "Event not found.";

                return RedirectToAction("Index");
            }
            catch (HttpRequestException)
            {
                TempData["ErrorMessage"] =
                    "Event enrolments are temporarily unavailable.";

                return RedirectToAction("Index");
            }
            catch (JsonException)
            {
                TempData["ErrorMessage"] =
                    "The enrolment information could not be loaded.";

                return RedirectToAction("Index");
            }
        }

        // Display registered participants and their race results.
        [HttpGet]
        public async Task<IActionResult> ManageResults(
            int eventId,
            [FromServices] ResultsApiService resultsService)
        {
            if (eventId <= 0)
                return BadRequest();

            var accessToken =
                HttpContext.Session.GetString("AccessToken");

            if (string.IsNullOrWhiteSpace(accessToken))
                return RedirectToAction("Login", "Account");

            try
            {
                var results = await resultsService
                    .GetOrganiserResultsAsync(eventId, accessToken);

                return View(results);
            }
            catch (HttpRequestException ex) when (
                ex.StatusCode == System.Net.HttpStatusCode.Forbidden)
            {
                return Forbid();
            }
            catch (HttpRequestException ex) when (
                ex.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                return NotFound();
            }
            catch (HttpRequestException)
            {
                TempData["ErrorMessage"] =
                    "Race results are temporarily unavailable.";

                return RedirectToAction("Index");
            }
            catch (JsonException)
            {
                TempData["ErrorMessage"] =
                    "Race results could not be loaded.";

                return RedirectToAction("Index");
            }
        }


        // Display the Capture Result form.
        [HttpGet]
        public async Task<IActionResult> CaptureResult(
            int eventId,
            int enrolmentId,
            [FromServices] ResultsApiService resultsService)
        {
            if (eventId <= 0 || enrolmentId <= 0)
                return BadRequest();

            var accessToken =
                HttpContext.Session.GetString("AccessToken");

            if (string.IsNullOrWhiteSpace(accessToken))
                return RedirectToAction("Login", "Account");

            try
            {
                var eventResults = await resultsService
                    .GetOrganiserResultsAsync(eventId, accessToken);

                foreach (var participant in eventResults
                    .GetProperty("participants").EnumerateArray())
                {
                    if (participant.GetProperty("enrolmentID")
                        .GetInt32() != enrolmentId)
                    {
                        continue;
                    }

                    if (participant.GetProperty("resultID")
                        .ValueKind != JsonValueKind.Null)
                    {
                        TempData["ErrorMessage"] =
                            "A result already exists for this participant.";

                        return RedirectToAction(
                            "ManageResults", new { eventId });
                    }

                    var model = new ResultViewModel
                    {
                        EventID = eventId,
                        EnrolmentID = enrolmentId,

                        EventTitle = eventResults
                            .GetProperty("eventTitle").GetString(),

                        ParticipantName =
                            participant.GetProperty("firstName").GetString()
                            + " " +
                            participant.GetProperty("surname").GetString(),

                        CategoryName = participant.GetProperty("categoryName").GetString(),
                        DistanceKm = participant.GetProperty("distanceKm").Deserialize<decimal?>()
                    };

                    return View(model);
                }

                TempData["ErrorMessage"] =
                    "An eligible enrolment could not be found.";

                return RedirectToAction(
                    "ManageResults", new { eventId });
            }
            catch (HttpRequestException ex) when (
                ex.StatusCode == System.Net.HttpStatusCode.Forbidden)
            {
                return Forbid();
            }
            catch (HttpRequestException)
            {
                TempData["ErrorMessage"] =
                    "Participant information could not be loaded.";

                return RedirectToAction("Index");
            }
            catch (JsonException)
            {
                TempData["ErrorMessage"] =
                    "Participant information could not be processed.";

                return RedirectToAction("Index");
            }
        }


        // Save a new race result.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CaptureResult(
            ResultViewModel model,
            [FromServices] ResultsApiService resultsService)
        {
            var accessToken =
                HttpContext.Session.GetString("AccessToken");

            if (string.IsNullOrWhiteSpace(accessToken))
                return RedirectToAction("Login", "Account");

            if (model.StartTime.HasValue &&
                model.FinishTime.HasValue &&
                model.FinishTime.Value <= model.StartTime.Value)
            {
                ModelState.AddModelError(
                    nameof(model.FinishTime),
                    "Finish time must be after start time.");
            }

            if (!ModelState.IsValid)
                return View(model);

            try
            {
                var message = await resultsService.CreateResultAsync(
                    new
                    {
                        model.EnrolmentID,
                        model.PositionCategory,
                        model.OverallPosition,
                        model.StartTime,
                        model.FinishTime
                    },
                    accessToken);

                TempData["SuccessMessage"] = message;

                return RedirectToAction(
                    "ManageResults",
                    new { eventId = model.EventID });
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
            }
            catch (HttpRequestException)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "The race result could not be saved.");
            }

            return View(model);
        }


        // Display the Edit Result form.
        [HttpGet]
        public async Task<IActionResult> EditResult(
            int resultId,
            [FromServices] ResultsApiService resultsService)
        {
            if (resultId <= 0)
                return BadRequest();

            var accessToken =
                HttpContext.Session.GetString("AccessToken");

            if (string.IsNullOrWhiteSpace(accessToken))
                return RedirectToAction("Login", "Account");

            try
            {
                var result = await resultsService
                    .GetResultByIdAsync(resultId, accessToken);

                var model = new ResultViewModel
                {
                    ResultID = result.GetProperty("resultID")
                        .GetInt32(),

                    EventID = result.GetProperty("eventID")
                        .GetInt32(),

                    EnrolmentID = result.GetProperty("enrolmentID")
                        .GetInt32(),

                    EventTitle = result.GetProperty("eventTitle")
                        .GetString(),

                    ParticipantName =
                        result.GetProperty("firstName").GetString()
                        + " " +
                        result.GetProperty("surname").GetString(),

                    CategoryName = result.GetProperty("categoryName").GetString(),
                    DistanceKm = result.GetProperty("distanceKm").Deserialize<decimal?>(),

                    PositionCategory = result
                        .GetProperty("positionCategory")
                        .Deserialize<int?>(),

                    OverallPosition = result
                        .GetProperty("overallPosition")
                        .Deserialize<int?>(),

                    PaceMinKm = result
                        .GetProperty("paceMinKm")
                        .Deserialize<decimal?>(),

                    StartTime = result
                        .GetProperty("startTime")
                        .Deserialize<TimeOnly?>(),

                    FinishTime = result
                        .GetProperty("finishTime")
                        .Deserialize<TimeOnly?>()
                };

                return View(model);
            }
            catch (HttpRequestException ex) when (
                ex.StatusCode == System.Net.HttpStatusCode.Forbidden)
            {
                return Forbid();
            }
            catch (HttpRequestException ex) when (
                ex.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                return NotFound();
            }
            catch (HttpRequestException)
            {
                TempData["ErrorMessage"] =
                    "The race result could not be loaded.";

                return RedirectToAction("Index");
            }
            catch (JsonException)
            {
                TempData["ErrorMessage"] =
                    "The race result could not be processed.";

                return RedirectToAction("Index");
            }
        }


        // Save changes to an existing race result.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditResult(
            ResultViewModel model,
            [FromServices] ResultsApiService resultsService)
        {
            if (model.ResultID <= 0)
                return BadRequest();

            var accessToken =
                HttpContext.Session.GetString("AccessToken");

            if (string.IsNullOrWhiteSpace(accessToken))
                return RedirectToAction("Login", "Account");

            if (model.StartTime.HasValue &&
                model.FinishTime.HasValue &&
                model.FinishTime.Value <= model.StartTime.Value)
            {
                ModelState.AddModelError(
                    nameof(model.FinishTime),
                    "Finish time must be after start time.");
            }

            if (!ModelState.IsValid)
                return View(model);

            try
            {
                var message = await resultsService.UpdateResultAsync(
     model.ResultID,
     new
     {
         model.EnrolmentID,
         model.PositionCategory,
         model.OverallPosition,
         model.StartTime,
         model.FinishTime
     },
     accessToken);

                TempData["SuccessMessage"] = message;

                return RedirectToAction(
                    "ManageResults",
                    new { eventId = model.EventID });
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
            }
            catch (HttpRequestException)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "The race result could not be updated.");
            }

            return View(model);
        }

        // Populate the event type dropdown.
        private async Task LoadEventTypesAsync()
        {
            var eventTypes =
                await _eventService.GetEventTypesAsync();

            ViewBag.EventTypes = eventTypes.Select(e =>
                new SelectListItem
                {
                    Value = e.GetProperty("eventTypeID")
                        .GetInt32().ToString(),

                    Text = e.GetProperty("typeName")
                        .GetString() ?? "Unknown"
                }).ToList();
        }
    }
}
