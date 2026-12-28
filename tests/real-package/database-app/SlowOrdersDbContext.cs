using Microsoft.EntityFrameworkCore;

public sealed class SlowOrder
{
    public int Id { get; set; }

    public int Total { get; set; }
}

public sealed class SlowOrdersDbContext(DbContextOptions<SlowOrdersDbContext> options) : DbContext(options)
{
    public DbSet<SlowOrder> Orders => Set<SlowOrder>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<SlowOrder>().ToTable("slow_orders", "dbo", table => table.HasTrigger("slow_orders_wait"));
}
