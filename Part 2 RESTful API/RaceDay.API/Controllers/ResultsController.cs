using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using RaceDay.API.Data;
using RaceDay.API.DTOs;
using RaceDay.API.Models;

namespace RaceDay.API.Controllers
{
    /// <summary>
    /// Provides access to sporting event results and allows
    /// authorised Organisers to capture and update results.
    /// </summary>
    [ApiController]
    [Route("api/results")]
    public class ResultsController : ControllerBase
    {
        private readonly RaceDayDbContext _context;

        public ResultsController(RaceDayDbContext context)
        {
            _context = context;
        }


        // GET: api/results/event/1
        [HttpGet("event/{eventId:int}")]
        public async Task<IActionResult> GetResultsByEvent(
            int eventId)
        {
            var eventExists = await _context.Events
                .AsNoTracking()
                .AnyAsync(e => e.EventID == eventId);

            if (!eventExists)
            {
                return NotFound(new
                {
                    Message = "Event not found."
                });
            }

            var results = await (
                from r in _context.Results.AsNoTracking()
                join en in _context.Enrolments
                    on r.EnrolmentID equals en.EnrolmentID
                join c in _context.EventCategories
                    on en.EventCategoryID equals c.EventCategoryID
                join e in _context.Events
                    on c.EventID equals e.EventID
                join p in _context.Participants
                    on en.ParticipantID equals p.ParticipantID
                where e.EventID == eventId
                orderby r.OverallPosition == null,
                        r.OverallPosition
                select new
                {
                    r.ResultID,
                    r.EnrolmentID,
                    e.EventID,
                    EventTitle = e.Title,
                    e.EventDate,
                    c.CategoryName,
                    c.DistanceKm,
                    p.FirstName,
                    p.Surname,
                    r.PositionCategory,
                    r.OverallPosition,
                    r.PaceMinKm,
                    r.StartTime,
                    r.FinishTime,
                    r.CapturedAt
                })
                .ToListAsync();

            return Ok(results);
        }


        // GET: api/results/participant/1
        [HttpGet("participant/{participantId:int}")]
        [Authorize(Roles = "Participant")]
        public async Task<IActionResult> GetResultsByParticipant(
            int participantId)
        {
            var participantClaim =
                User.FindFirst("participantId")?.Value;

            if (!int.TryParse(
                participantClaim, out int loggedInParticipantId))
            {
                return Forbid();
            }

            // Participants may only access their own results.
            if (loggedInParticipantId != participantId)
                return Forbid();

            return await LoadParticipantResults(participantId);
        }


        // GET: api/results/my-results
        [HttpGet("my-results")]
        [Authorize(Roles = "Participant")]
        public async Task<IActionResult> GetMyResults()
        {
            var participantClaim =
                User.FindFirst("participantId")?.Value;

            if (!int.TryParse(
                participantClaim, out int participantId))
            {
                return Forbid();
            }

            return await LoadParticipantResults(participantId);
        }


        // Retrieve the Participant's personal race history.
        private async Task<IActionResult> LoadParticipantResults(
            int participantId)
        {
            var participantExists = await _context.Participants
                .AsNoTracking()
                .AnyAsync(p => p.ParticipantID == participantId);

            if (!participantExists)
            {
                return NotFound(new
                {
                    Message = "Participant not found."
                });
            }

            var results = await (
                from r in _context.Results.AsNoTracking()
                join en in _context.Enrolments
                    on r.EnrolmentID equals en.EnrolmentID
                join c in _context.EventCategories
                    on en.EventCategoryID equals c.EventCategoryID
                join e in _context.Events
                    on c.EventID equals e.EventID
                where en.ParticipantID == participantId
                orderby e.EventDate descending
                select new
                {
                    r.ResultID,
                    r.EnrolmentID,
                    e.EventID,
                    EventTitle = e.Title,
                    e.EventDate,
                    e.Location,
                    c.CategoryName,
                    c.DistanceKm,
                    en.ConfirmationCode,
                    r.PositionCategory,
                    r.OverallPosition,
                    r.PaceMinKm,
                    r.StartTime,
                    r.FinishTime,
                    r.CapturedAt
                })
                .ToListAsync();

            return Ok(results);
        }


        // GET: api/results/organiser/event/1
        // Retrieve eligible participants and existing results.
        [HttpGet("organiser/event/{eventId:int}")]
        [Authorize(Roles = "Organiser")]
        public async Task<IActionResult> GetOrganiserResults(
            int eventId)
        {
            var adminClaim = User.FindFirst("adminId")?.Value;

            if (!int.TryParse(adminClaim, out int adminId))
                return Forbid();

            var eventItem = await _context.Events
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.EventID == eventId);

            if (eventItem == null)
                return NotFound(new
                {
                    Message = "Event not found."
                });

            if (eventItem.AdminID != adminId)
                return Forbid();

            var participants = await (
                from en in _context.Enrolments.AsNoTracking()
                join c in _context.EventCategories
                    on en.EventCategoryID equals c.EventCategoryID
                join p in _context.Participants
                    on en.ParticipantID equals p.ParticipantID
                join r in _context.Results
                    on en.EnrolmentID equals r.EnrolmentID
                    into resultGroup
                from r in resultGroup.DefaultIfEmpty()
                where c.EventID == eventId
                    && en.EventStatus == "Registered"
                orderby p.Surname, p.FirstName
                select new
                {
                    en.EnrolmentID,
                    en.ParticipantID,
                    p.FirstName,
                    p.Surname,
                    c.CategoryName,
                    c.DistanceKm,
                    en.ConfirmationCode,
                    en.EventStatus,
                    ResultID = r == null
                        ? (int?)null : r.ResultID,
                    PositionCategory = r == null
                        ? null : r.PositionCategory,
                    OverallPosition = r == null
                        ? null : r.OverallPosition,
                    PaceMinKm = r == null
                        ? null : r.PaceMinKm,
                    StartTime = r == null
                        ? null : r.StartTime,
                    FinishTime = r == null
                        ? (TimeOnly?)null : r.FinishTime
                })
                .ToListAsync();

            return Ok(new
            {
                eventItem.EventID,
                EventTitle = eventItem.Title,
                eventItem.EventDate,
                eventItem.StatusOfEvent,
                TotalParticipants = participants.Count,
                ResultsCaptured = participants.Count(
                    p => p.ResultID.HasValue),
                ResultsOutstanding = participants.Count(
                    p => !p.ResultID.HasValue),
                Participants = participants
            });
        }


        // GET: api/results/1
        [HttpGet("{resultId:int}")]
        [Authorize(Roles = "Organiser")]
        public async Task<IActionResult> GetResultById(
            int resultId)
        {
            var adminClaim = User.FindFirst("adminId")?.Value;

            if (!int.TryParse(adminClaim, out int adminId))
                return Forbid();

            var result = await (
                from r in _context.Results.AsNoTracking()
                join en in _context.Enrolments
                    on r.EnrolmentID equals en.EnrolmentID
                join c in _context.EventCategories
                    on en.EventCategoryID equals c.EventCategoryID
                join e in _context.Events
                    on c.EventID equals e.EventID
                join p in _context.Participants
                    on en.ParticipantID equals p.ParticipantID
                where r.ResultID == resultId
                select new
                {
                    r.ResultID,
                    r.EnrolmentID,
                    e.EventID,
                    e.AdminID,
                    EventTitle = e.Title,
                    c.CategoryName,
                    c.DistanceKm,
                    p.FirstName,
                    p.Surname,
                    r.PositionCategory,
                    r.OverallPosition,
                    r.PaceMinKm,
                    r.StartTime,
                    r.FinishTime,
                    r.CapturedAt
                })
                .FirstOrDefaultAsync();

            if (result == null)
                return NotFound(new
                {
                    Message = "Result not found."
                });

            if (result.AdminID != adminId)
                return Forbid();

            return Ok(result);
        }


        // POST: api/results
        [HttpPost]
        [Authorize(Roles = "Organiser")]
        public async Task<IActionResult> CreateResult(
            [FromBody] CreateResultRequest request)
        {
            var adminClaim = User.FindFirst("adminId")?.Value;

            if (!int.TryParse(adminClaim, out int adminId))
                return Forbid();

            if (!request.FinishTime.HasValue)
            {
                return BadRequest(new
                {
                    Message = "Finish time is required."
                });
            }

            if (request.StartTime.HasValue &&
                request.FinishTime.Value <= request.StartTime.Value)
            {
                return BadRequest(new
                {
                    Message = "Finish time must be after start time."
                });
            }

            var enrolment = await (
                from en in _context.Enrolments.AsNoTracking()
                join c in _context.EventCategories
                    on en.EventCategoryID equals c.EventCategoryID
                join e in _context.Events
                    on c.EventID equals e.EventID
                where en.EnrolmentID == request.EnrolmentID
                select new
                {
                    en.EnrolmentID,
                    en.EventStatus,
                    e.AdminID,
                    e.EventDate,
                    e.StartTime,
                    e.StatusOfEvent,
                    c.DistanceKm
                })
                .FirstOrDefaultAsync();

            if (enrolment == null)
                return NotFound(new
                {
                    Message = "Enrolment not found."
                });

            if (enrolment.AdminID != adminId)
                return Forbid();

            if (enrolment.EventStatus != "Registered")
            {
                return BadRequest(new
                {
                    Message = "Results can only be captured for registered enrolments."
                });
            }

            if (enrolment.StatusOfEvent == "Cancelled")
            {
                return BadRequest(new
                {
                    Message = "Results cannot be captured for a cancelled event."
                });
            }

            var southAfricaNow = DateTime.UtcNow.AddHours(2);

            var eventStart = enrolment.EventDate
                .ToDateTime(enrolment.StartTime);

            if (eventStart > southAfricaNow)
            {
                return BadRequest(new
                {
                    Message = "Results cannot be captured before the event starts."
                });
            }

            var raceFinish = enrolment.EventDate
                .ToDateTime(request.FinishTime.Value);

            if (raceFinish > southAfricaNow)
            {
                return BadRequest(new
                {
                    Message = "Finish time cannot be in the future."
                });
            }

            bool resultExists = await _context.Results
                .AnyAsync(r =>
                    r.EnrolmentID == request.EnrolmentID);

            if (resultExists)
            {
                return Conflict(new
                {
                    Message = "A result already exists for this enrolment."
                });
            }

            // Calculate pace using the registered category distance.
            decimal? calculatedPace = CalculatePace(
                request.StartTime,
                request.FinishTime.Value,
                enrolment.DistanceKm);

            var result = new Result
            {
                EnrolmentID = request.EnrolmentID,
                PositionCategory = request.PositionCategory,
                OverallPosition = request.OverallPosition,
                PaceMinKm = calculatedPace,
                StartTime = request.StartTime,
                FinishTime = request.FinishTime.Value,
                CapturedByAdminID = adminId
            };

            _context.Results.Add(result);

            await _context.SaveChangesAsync();

            return CreatedAtAction(
                nameof(GetResultById),
                new { resultId = result.ResultID },
                new
                {
                    Message = "Result captured successfully.",
                    result.ResultID,
                    result.EnrolmentID,
                    result.PositionCategory,
                    result.OverallPosition,
                    result.PaceMinKm,
                    result.StartTime,
                    result.FinishTime,
                    result.CapturedByAdminID
                });
        }


        // PUT: api/results/1
        [HttpPut("{resultId:int}")]
        [Authorize(Roles = "Organiser")]
        public async Task<IActionResult> UpdateResult(
            int resultId,
            [FromBody] CreateResultRequest request)
        {
            var adminClaim = User.FindFirst("adminId")?.Value;

            if (!int.TryParse(adminClaim, out int adminId))
                return Forbid();

            var result = await _context.Results
                .FirstOrDefaultAsync(r => r.ResultID == resultId);

            if (result == null)
                return NotFound(new
                {
                    Message = "Result not found."
                });

            var enrolment = await (
                from en in _context.Enrolments.AsNoTracking()
                join c in _context.EventCategories
                    on en.EventCategoryID equals c.EventCategoryID
                join e in _context.Events
                    on c.EventID equals e.EventID
                where en.EnrolmentID == result.EnrolmentID
                select new
                {
                    en.EventStatus,
                    e.AdminID,
                    e.EventDate,
                    e.StartTime,
                    e.StatusOfEvent,
                    c.DistanceKm
                })
                .FirstOrDefaultAsync();

            if (enrolment == null)
                return NotFound(new
                {
                    Message = "Associated enrolment not found."
                });

            if (enrolment.AdminID != adminId)
                return Forbid();

            if (request.EnrolmentID != result.EnrolmentID)
            {
                return BadRequest(new
                {
                    Message = "The associated enrolment cannot be changed."
                });
            }

            if (enrolment.EventStatus == "Cancelled" ||
                enrolment.StatusOfEvent == "Cancelled")
            {
                return BadRequest(new
                {
                    Message = "Results for cancelled enrolments or events cannot be updated."
                });
            }

            if (!request.FinishTime.HasValue)
            {
                return BadRequest(new
                {
                    Message = "Finish time is required."
                });
            }

            if (request.StartTime.HasValue &&
                request.FinishTime.Value <= request.StartTime.Value)
            {
                return BadRequest(new
                {
                    Message = "Finish time must be after start time."
                });
            }

            var southAfricaNow = DateTime.UtcNow.AddHours(2);

            var eventStart = enrolment.EventDate
                .ToDateTime(enrolment.StartTime);

            var raceFinish = enrolment.EventDate
                .ToDateTime(request.FinishTime.Value);

            if (eventStart > southAfricaNow ||
                raceFinish > southAfricaNow)
            {
                return BadRequest(new
                {
                    Message = "Race results cannot contain future event or finish times."
                });
            }

            // Recalculate pace whenever race times are updated.
            decimal? calculatedPace = CalculatePace(
                request.StartTime,
                request.FinishTime.Value,
                enrolment.DistanceKm);

            // Update only the permitted result properties.
            result.PositionCategory = request.PositionCategory;
            result.OverallPosition = request.OverallPosition;
            result.PaceMinKm = calculatedPace;
            result.StartTime = request.StartTime;
            result.FinishTime = request.FinishTime.Value;

            await _context.SaveChangesAsync();

            return Ok(new
            {
                Message = "Result updated successfully.",
                result.ResultID,
                result.EnrolmentID,
                result.PositionCategory,
                result.OverallPosition,
                result.PaceMinKm,
                result.StartTime,
                result.FinishTime
            });
        }


        // Automatically calculate race pace in minutes per kilometre.
        private static decimal? CalculatePace(
            TimeOnly? startTime,
            TimeOnly finishTime,
            decimal? distanceKm)
        {
            // Pace cannot be calculated without valid race information.
            if (!startTime.HasValue ||
                !distanceKm.HasValue ||
                distanceKm.Value <= 0 ||
                finishTime <= startTime.Value)
            {
                return null;
            }

            // Calculate the total race duration in minutes.
            decimal durationMinutes =
                (decimal)(finishTime - startTime.Value)
                .TotalMinutes;

            // Divide the duration by the category distance.
            decimal pace =
                durationMinutes / distanceKm.Value;

            // Round pace to two decimal places.
            return Math.Round(
                pace,
                2,
                MidpointRounding.AwayFromZero);
        }
    }
}