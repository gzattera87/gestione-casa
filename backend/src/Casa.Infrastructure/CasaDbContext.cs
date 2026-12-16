using System.Reflection;
using Casa.Domain;
using Casa.Domain.Contesto;
using Microsoft.EntityFrameworkCore;

namespace Casa.Infrastructure;

public class CasaDbContext(
    DbContextOptions options,
    IAbitazioneCorrente abitazioneCorrente,
    TimeProvider timeProvider) : DbContext(options)
{
    private static readonly MethodInfo ApplicaFiltroMethod = typeof(CasaDbContext)
        .GetMethod(nameof(ApplicaFiltroAbitazione), BindingFlags.NonPublic | BindingFlags.Instance)!;

    public DbSet<Utente> Utenti => Set<Utente>();
    public DbSet<Abitazione> Abitazioni => Set<Abitazione>();
    public DbSet<MembroAbitazione> MembriAbitazione => Set<MembroAbitazione>();
    public DbSet<Categoria> Categorie => Set<Categoria>();
    public DbSet<SogliaSpesa> SoglieSpesa => Set<SogliaSpesa>();
    public DbSet<ModalitaPagamento> ModalitaPagamento => Set<ModalitaPagamento>();
    public DbSet<Fornitore> Fornitori => Set<Fornitore>();
    public DbSet<Conto> Conti => Set<Conto>();
    public DbSet<IntestatarioConto> IntestatariConti => Set<IntestatarioConto>();
    public DbSet<Movimento> Movimenti => Set<Movimento>();
    public DbSet<MovimentoRicorrente> MovimentiRicorrenti => Set<MovimentoRicorrente>();
    public DbSet<CategoriaUtenza> CategorieUtenza => Set<CategoriaUtenza>();
    public DbSet<Utenza> Utenze => Set<Utenza>();
    public DbSet<Bolletta> Bollette => Set<Bolletta>();
    public DbSet<InvitoAbitazione> InvitiAbitazione => Set<InvitoAbitazione>();
    public DbSet<QuotaMembro> QuoteMembri => Set<QuotaMembro>();
    public DbSet<QuotaMovimento> QuoteMovimenti => Set<QuotaMovimento>();
    public DbSet<Regolamento> Regolamenti => Set<Regolamento>();
    public DbSet<DispositivoNotifiche> DispositiviNotifiche => Set<DispositivoNotifiche>();
    public DbSet<PromemoriaInviato> PromemoriaInviati => Set<PromemoriaInviato>();
    public DbSet<VoceDareAvere> VociDareAvere => Set<VoceDareAvere>();
    public DbSet<ListaSpesa> ListeSpesa => Set<ListaSpesa>();
    public DbSet<ArticoloSpesa> ArticoliSpesa => Set<ArticoloSpesa>();

    /// <summary>
    /// Id usato dal filtro globale. Null se nessuna abitazione è impostata: in quel caso
    /// le entità <see cref="IDiAbitazione"/> non sono visibili.
    /// </summary>
    private int? AbitazioneFiltroId => abitazioneCorrente.Impostata ? abitazioneCorrente.Id : null;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.UseIdentityByDefaultColumns();
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CasaDbContext).Assembly);

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            // Tabelle al singolare, con il nome dell'entità.
            if (entityType.BaseType is null && !entityType.IsOwned())
            {
                entityType.SetTableName(entityType.ClrType.Name);
            }

            if (entityType.BaseType is null && typeof(IDiAbitazione).IsAssignableFrom(entityType.ClrType))
            {
                ApplicaFiltroMethod.MakeGenericMethod(entityType.ClrType).Invoke(this, [modelBuilder]);
            }
        }
    }

    private void ApplicaFiltroAbitazione<T>(ModelBuilder modelBuilder) where T : class, IDiAbitazione
        => modelBuilder.Entity<T>().HasQueryFilter(e => e.AbitazioneId == AbitazioneFiltroId);

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        PrimaDelSalvataggio();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        PrimaDelSalvataggio();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void PrimaDelSalvataggio()
    {
        var adesso = timeProvider.GetUtcNow();

        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.Entity is Entita entita)
            {
                switch (entry.State)
                {
                    case EntityState.Added:
                        entita.CreatoIl = adesso;
                        entita.ModificatoIl = adesso;
                        break;
                    case EntityState.Modified:
                        entita.ModificatoIl = adesso;
                        entry.Property(nameof(Entita.CreatoIl)).IsModified = false;
                        break;
                }
            }

            if (entry.Entity is IDiAbitazione diAbitazione
                && entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            {
                ControllaAbitazione(entry, diAbitazione);
            }
        }
    }

    private void ControllaAbitazione(
        Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry entry,
        IDiAbitazione entita)
    {
        if (!abitazioneCorrente.Impostata)
        {
            throw new AbitazioneNonValidaException(
                $"Impossibile salvare {entry.Metadata.ClrType.Name}: nessuna abitazione corrente.");
        }

        var correnteId = abitazioneCorrente.Id;

        if (entry.State == EntityState.Added && entita.AbitazioneId == 0)
        {
            entita.AbitazioneId = correnteId;
            return;
        }

        var originale = entry.State == EntityState.Added
            ? entita.AbitazioneId
            : entry.Property(nameof(IDiAbitazione.AbitazioneId)).OriginalValue as int?;

        if (entita.AbitazioneId != correnteId || originale != correnteId)
        {
            throw new AbitazioneNonValidaException(
                $"{entry.Metadata.ClrType.Name} appartiene a un'abitazione diversa da quella corrente.");
        }
    }
}
