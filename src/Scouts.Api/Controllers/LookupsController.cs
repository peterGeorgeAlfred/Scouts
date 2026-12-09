using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Scouts.Api.Data;
using Scouts.Shared;

namespace Scouts.Api.Controllers;

[ApiController, Route("api/lookups"), Authorize]
public sealed class LookupsController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<LookupsDto>> Get(CancellationToken ct) => new LookupsDto(
        await db.Genders.AsNoTracking().OrderBy(x => x.SortOrder).Select(x => new LookupDto(x.Id, x.NameAr, x.NameEn, x.SortOrder)).ToListAsync(ct),
        await db.AcademicGrades.AsNoTracking().OrderBy(x => x.SortOrder).Select(x => new LookupDto(x.Id, x.NameAr, x.NameEn, x.SortOrder)).ToListAsync(ct),
        await db.LeadershipPositions.AsNoTracking().OrderBy(x => x.SortOrder).Select(x => new LookupDto(x.Id, x.NameAr, x.NameEn, x.SortOrder)).ToListAsync(ct));
}
