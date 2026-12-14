using GunshipMidiPlayer.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace GunshipMidiPlayer.Data;

public class LyreContext : DbContext
{
    public LyreContext(DbContextOptions<LyreContext> options) : base(options) { }

    public DbSet<History> History { get; set; } = null!;
}