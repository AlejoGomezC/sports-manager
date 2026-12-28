using Microsoft.EntityFrameworkCore;

namespace Sports.Infrastructure.Persistence;

internal sealed class SportsDbContext(DbContextOptions<SportsDbContext> options) : DbContext(options);
