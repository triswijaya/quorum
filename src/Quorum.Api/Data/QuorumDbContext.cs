using Microsoft.EntityFrameworkCore;

namespace Quorum.Api.Data;

public sealed class QuorumDbContext(DbContextOptions<QuorumDbContext> options) : DbContext(options);
