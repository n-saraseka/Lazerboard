using Lazerboard.Data.Database.Entities;
using Lazerboard.Data.Database.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Lazerboard.Data.Database.Repositories;

public class ModRepository(ScoreDataContext db)  : BaseRepository<Mod, int>(db), IModRepository
{ 
    public Task<List<Mod>> GetByAcronymsAsync(List<string> acronyms, CancellationToken cancellationToken) =>
        GetAll().AsNoTracking().Where(m => acronyms.Contains(m.Acronym)).ToListAsync(cancellationToken);
}