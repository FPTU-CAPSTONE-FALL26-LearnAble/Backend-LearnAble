using LearnAble.BE.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public class AuthenticationRepository<T>(LearnAbleDbContext context) : GenericRepository<T>(context), IAuthenticationRepository<T> where T : class
{
    public override IQueryable<T> GetQueryable()
    {
        return base.GetQueryable().IgnoreQueryFilters().AsNoTracking();
    }
}
