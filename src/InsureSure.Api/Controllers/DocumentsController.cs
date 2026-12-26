using InsureSure.Api.Infrastructure;
using InsureSure.Core.Interfaces;
using InsureSure.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InsureSure.Api.Controllers;

/// <summary>The only way to read an uploaded file: stored outside wwwroot, served after an ownership or staff check.</summary>
[ApiController, Route("api/documents"), Authorize]
public class DocumentsController(AppDbContext db, IFileStorageService files, CurrentUser current) : ControllerBase
{
    [HttpGet("{id:int}")]
    public async Task<IActionResult> Open(int id, bool download = false)
    {
        var doc = await db.ClaimDocuments.AsNoTracking().Include(d => d.Claim).ThenInclude(c => c!.Policy).FirstOrDefaultAsync(d => d.DocumentId == id)
            ?? throw new NotFoundException("Document not found.");
        if (!current.IsStaff && doc.Claim!.Policy!.CustomerId != (await current.CustomerAsync()).CustomerId)
            throw new NotFoundException("Document not found.");

        Stream stream;
        try { stream = files.OpenRead(doc.ClaimId, doc.StoredFileName); }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException) { throw new NotFoundException("The file is no longer available."); }

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Content-Security-Policy"] = "default-src 'none'; img-src 'self'; style-src 'unsafe-inline'; object-src 'self'";
        return download ? File(stream, doc.ContentType, doc.OriginalFileName) : File(stream, doc.ContentType, enableRangeProcessing: true);
    }
}
