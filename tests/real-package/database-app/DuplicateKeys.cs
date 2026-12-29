using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

public sealed class DuplicateKey
{
    public int Id { get; set; }

    public required string Name { get; set; }
}

public sealed class DuplicateKeysDbContext(DbContextOptions<DuplicateKeysDbContext> options) : DbContext(options)
{
    public DbSet<DuplicateKey> Keys => Set<DuplicateKey>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<DuplicateKey>().ToTable("duplicate_names");
    }
}

[ApiController]
public sealed class DuplicateKeyController(DuplicateKeysDbContext database) : ControllerBase
{
    [HttpGet("db/postgres/duplicate-key")]
    [HttpGet("db/sqlserver/duplicate-key")]
    public async Task<IActionResult> Save()
    {
        database.Keys.Add(new DuplicateKey { Name = "taken" });
        return Ok(await database.SaveChangesAsync());
    }
}
