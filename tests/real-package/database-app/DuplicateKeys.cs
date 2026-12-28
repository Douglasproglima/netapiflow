using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

public sealed class DuplicateKey
{
    public int Id { get; set; }
}

public sealed class DuplicateKeysDbContext(DbContextOptions<DuplicateKeysDbContext> options) : DbContext(options)
{
    public DbSet<DuplicateKey> Keys => Set<DuplicateKey>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var key = modelBuilder.Entity<DuplicateKey>().ToTable("duplicate_keys");
        key.Property(row => row.Id).ValueGeneratedNever();
    }
}

[ApiController]
public sealed class DuplicateKeyController(DuplicateKeysDbContext database) : ControllerBase
{
    [HttpGet("db/postgres/duplicate-key")]
    [HttpGet("db/sqlserver/duplicate-key")]
    public async Task<IActionResult> Save()
    {
        database.Keys.Add(new DuplicateKey { Id = 1 });
        return Ok(await database.SaveChangesAsync());
    }
}
