using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RaceDay.API.Data;
using RaceDay.API.DTOs;
using RaceDay.API.Models;
using System.Security.Claims;

namespace RaceDay.API.Controllers
{
    [ApiController]
    [Route("api/enrolments")]
    public class EnrolmentsController : ControllerBase
    {
        private readonly RaceDayDbContext _context;

        public EnrolmentsController(RaceDayDbContext context)
        {
            _context = context;
        }

        // GET: api/enrolments/event/1/count
        [HttpGet("event/{eventId:int}/count")]
        public async Task<IActionResult> GetEnrolmentCountByEvent(int eventId)
        {
            var eventExists = await _context.Events.AsNoTracking()
                .AnyAsync(e => e.EventID == eventId);

            if (!eventExists)
                return NotFound(new { Message = "Event not found." });

            var query = _context.Enrolments.AsNoTracking()
                .Where(en => _context.EventCategories.Any(c =>
                    c.EventCategoryID == en.EventCategoryID && c.EventID == eventId));

            var total = await query.CountAsync();
            var active = await query.CountAsync(e => e.EventStatus == "Registered");
            var cancelled = await query.CountAsync(e => e.EventStatus == "Cancelled");

            return Ok(new
            {
                EventID = eventId,
                TotalEnrolments = total,
                ActiveEnrolments = active,
                CancelledEnrolments = cancelled
            });
        }

        // GET: api/enrolments/event/1/participants
        [HttpGet("event/{eventId:int}/participants")]
        [Authorize(Roles = "Organiser")]
        public async Task<IActionResult> GetEventParticipants(int eventId)
        {
            if (!int.TryParse(User.FindFirstValue("adminId"), out int adminId))
                return Unauthorized(new { Message = "Valid organiser authentication is required." });

            var raceEvent = await _context.Events.AsNoTracking()
                .FirstOrDefaultAsync(e => e.EventID == eventId && e.AdminID == adminId);

            if (raceEvent == null)
                return NotFound(new { Message = "Event not found or not owned by you." });

            var enrolments = await (
                from enrolment in _context.Enrolments.AsNoTracking()
                join category in _context.EventCategories on enrolment.EventCategoryID equals category.EventCategoryID
                join participant in _context.Participants on enrolment.ParticipantID equals participant.ParticipantID
                where category.EventID == eventId
                orderby participant.Surname, participant.FirstName, enrolment.EnrolmentID
                select new
                {
                    enrolment.EnrolmentID,
                    enrolment.ParticipantID,
                    participant.FirstName,
                    participant.Surname,
                    category.EventCategoryID,
                    category.CategoryName,
                    enrolment.EnrolmentDate,
                    enrolment.EventStatus,
                    enrolment.PaymentStatus,
                    enrolment.AmountPaid,
                    enrolment.ConfirmationCode
                }).ToListAsync();

            return Ok(new
            {
                raceEvent.EventID,
                EventTitle = raceEvent.Title,
                TotalEnrolments = enrolments.Count,
                ActiveEnrolments = enrolments.Count(e => e.EventStatus == "Registered"),
                CancelledEnrolments = enrolments.Count(e => e.EventStatus == "Cancelled"),
                Enrolments = enrolments
            });
        }

        // PUT: api/enrolments/5/cancel
        [HttpPut("{enrolmentId:int}/cancel")]
        [Authorize(Roles = "Participant")]
        public async Task<IActionResult> CancelEnrolment(int enrolmentId)
        {
            var participantIdClaim = User.FindFirstValue("participantId");
            if (!int.TryParse(participantIdClaim, out int participantId))
                return Unauthorized(new { Message = "Valid participant authentication is required." });

            var enrolment = await _context.Enrolments.FirstOrDefaultAsync(e =>
                e.EnrolmentID == enrolmentId && e.ParticipantID == participantId);

            if (enrolment == null)
                return NotFound(new { Message = "Enrolment not found." });

            if (!string.Equals(enrolment.EventStatus, "Registered", StringComparison.OrdinalIgnoreCase))
                return BadRequest(new { Message = "Only registered enrolments can be cancelled." });

            var category = await _context.EventCategories.AsNoTracking()
                .Include(c => c.Event)
                .FirstOrDefaultAsync(c => c.EventCategoryID == enrolment.EventCategoryID);

            if (category == null || category.Event == null)
                return NotFound(new { Message = "The associated event could not be found." });

            var saTimeZone = TimeZoneInfo.FindSystemTimeZoneById("South Africa Standard Time");
            var southAfricanNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, saTimeZone);
            var today = DateOnly.FromDateTime(southAfricanNow);

            if (today >= category.Event.EventDate)
                return BadRequest(new { Message = "Enrolments cannot be cancelled on or after the event date." });

            if (enrolment.AmountPaid > 0 ||
                string.Equals(enrolment.PaymentStatus, "Paid", StringComparison.OrdinalIgnoreCase))
                return BadRequest(new { Message = "Please contact the organiser to cancel a paid enrolment." });

            enrolment.EventStatus = "Cancelled";
            await _context.SaveChangesAsync();

            return Ok(new
            {
                Message = "Your enrolment has been cancelled successfully.",
                enrolment.EnrolmentID,
                enrolment.EventStatus
            });
        }

        // GET: api/enrolments/my-enrolments
        [HttpGet("my-enrolments")]
        [Authorize(Roles = "Participant")]
        public async Task<IActionResult> GetMyEnrolments()
        {
            var participantIdClaim = User.FindFirstValue("participantId");
            if (!int.TryParse(participantIdClaim, out int participantId))
                return Unauthorized(new { Message = "Valid participant authentication is required." });

            var enrolments = await (
                from enrolment in _context.Enrolments.AsNoTracking()
                join category in _context.EventCategories on enrolment.EventCategoryID equals category.EventCategoryID
                join raceEvent in _context.Events on category.EventID equals raceEvent.EventID
                where enrolment.ParticipantID == participantId
                orderby raceEvent.EventDate descending
                select new
                {
                    enrolment.EnrolmentID,
                    enrolment.EventCategoryID,
                    raceEvent.EventID,
                    EventTitle = raceEvent.Title,
                    raceEvent.EventDate,
                    raceEvent.StartTime,
                    raceEvent.Location,
                    category.CategoryName,
                    category.DistanceKm,
                    enrolment.EnrolmentDate,
                    enrolment.EventStatus,
                    enrolment.PaymentStatus,
                    enrolment.AmountPaid,
                    enrolment.ConfirmationCode
                }).ToListAsync();

            return Ok(enrolments);
        }

        // POST: api/enrolments
        [HttpPost]
        [Authorize(Roles = "Participant")]
        public async Task<IActionResult> CreateEnrolment([FromBody] CreateEnrolmentRequest request)
        {
            var participantIdClaim = User.FindFirstValue("participantId");
            if (!int.TryParse(participantIdClaim, out int participantId))
                return Unauthorized(new { Message = "Valid Participant authentication is required." });

            var category = await _context.EventCategories.AsNoTracking()
                .Include(c => c.Event)
                .FirstOrDefaultAsync(c => c.EventCategoryID == request.EventCategoryID);

            if (category == null)
                return NotFound(new { Message = "Event category not found." });
            if (category.Event == null)
                return NotFound(new { Message = "The event associated with this category was not found." });

            var saTimeZone = TimeZoneInfo.FindSystemTimeZoneById("South Africa Standard Time");
            var southAfricanNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, saTimeZone);
            var today = DateOnly.FromDateTime(southAfricanNow);

            if (!string.Equals(category.Event.StatusOfEvent, "Upcoming", StringComparison.OrdinalIgnoreCase))
                return BadRequest(new { Message = "Registration is unavailable for this event." });
            if (today == category.Event.EventDate)
                return BadRequest(new { Message = "Event is today." });
            if (today > category.Event.EventDate)
                return BadRequest(new { Message = "Event has ended." });
            if (today < category.Event.RegistrationOpens)
                return BadRequest(new { Message = "Registration for this event has not opened yet." });
            if (today > category.Event.RegistrationCloses)
                return BadRequest(new { Message = "Registration for this event has closed." });

            var categoryExists = await _context.EventCategories.AnyAsync(c => c.EventCategoryID == request.EventCategoryID);
            if (!categoryExists)
                return NotFound(new { Message = "Event category not found." });

            // Validate age on the event date.
            var participant = await _context.Participants.AsNoTracking()
                .FirstOrDefaultAsync(p => p.ParticipantID == participantId);
            if (participant == null)
                return NotFound(new { Message = "Participant profile not found." });

            var dateOfBirth = participant.DateOfBirth;
            var eventDate = category.Event.EventDate;
            if (dateOfBirth == default || dateOfBirth > today)
                return BadRequest(new { Message = "Your profile contains an invalid date of birth." });

            int age = eventDate.Year - dateOfBirth.Year;
            if (dateOfBirth.AddYears(age) > eventDate)
                age--;

            if (category.MinAge.HasValue && age < category.MinAge.Value)
                return BadRequest(new { Message = $"You must be at least {category.MinAge.Value} years old on the event date to enrol in this category. Your age on the event date will be {age}." });
            if (category.MaxAge.HasValue && age > category.MaxAge.Value)
                return BadRequest(new { Message = $"The maximum age for this category is {category.MaxAge.Value} years. Your age on the event date will be {age}." });

            // Prevent duplicate enrolments while allowing re-enrolment
            // after a previous cancellation.
            var alreadyEnrolled = await _context.Enrolments
                .AnyAsync(e =>
                    e.ParticipantID == participantId &&
                    e.EventCategoryID == request.EventCategoryID &&
                    e.EventStatus != "Cancelled");

            if (alreadyEnrolled)
            {
                return Conflict(new
                {
                    Message = "You are already enrolled in this event category."
                });
            }

            var confirmationCode = "RD-" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();
            var enrolment = new Enrolment
            {
                ParticipantID = participantId,
                EventCategoryID = request.EventCategoryID,
                EnrolmentDate = DateTime.UtcNow,
                EventStatus = "Registered",
                PaymentStatus = "Pending",
                AmountPaid = 0m,
                ConfirmationCode = confirmationCode
            };

            _context.Enrolments.Add(enrolment);
            await _context.SaveChangesAsync();

            return StatusCode(201, new
            {
                Message = "Event enrolment created successfully.",
                enrolment.EnrolmentID,
                enrolment.ParticipantID,
                enrolment.EventCategoryID,
                enrolment.ConfirmationCode,
                enrolment.PaymentStatus
            });
        }
    }
}
