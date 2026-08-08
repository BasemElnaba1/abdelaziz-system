using HossamFullAuth.Repositories.ApplicationLog.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Repositories.ApplicationLog.Repository
{
    public class ApplicationLogRepository : Repository<Models.ApplicationLog>, IApplicationLogRepository
    {
        public ApplicationLogRepository(DbContext context) : base(context)
        {
        }
    }
}
