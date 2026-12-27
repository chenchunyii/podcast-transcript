using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Podcast.Services;

namespace Podcast.Api.Controllers
{
    [ApiController]
    [Route("api/episodes")]
    public class EpisodesController(EpisodeService service) : ControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<PagedResult<EpisodeSummaryDto>>> GetPage(
            CancellationToken ct,
            [FromQuery, Range(1, int.MaxValue)] int page = 1,
            [FromQuery, Range(1, 100)] int pageSize = 20)
        {
            var result = await service.GetPageAsync(page, pageSize, ct);

            return Ok(result);
        }

        [HttpGet("{id:long}")]
        public async Task<ActionResult<EpisodeDetailDto>> GetById(long id, CancellationToken ct)
        {
            var episode = await service.GetByIdAsync(id, ct);

            if (episode is null)
            {
                return NotFound();
            }

            return Ok(episode);
        }
    }

}