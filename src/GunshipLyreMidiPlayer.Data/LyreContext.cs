using GunshipLyreMidiPlayer.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace GunshipLyreMidiPlayer.Data;

public class LyreContext : DbContext
{
    public LyreContext(DbContextOptions<LyreContext> options) : base(options) { }

    public DbSet<History> History { get; set; } = null!;
}