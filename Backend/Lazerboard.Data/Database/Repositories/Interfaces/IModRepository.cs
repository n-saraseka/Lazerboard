using Lazerboard.Data.Database.Entities;

namespace Lazerboard.Data.Database.Repositories.Interfaces;

public interface IModRepository : IRepository<Mod, int>
{
    Task<List<Mod>> GetByAcronymsAsync(List<string> acronyms, CancellationToken cancellationToken);
}