using System;
using System.Collections.Generic;
using System.Linq.Expressions;

namespace HossamFullAuth.Repositories.Interfaces
{
    public interface IRepository<TEntity> where TEntity : class
    {
        TEntity Get(int id);
        IEnumerable<TEntity> GetAllIncludingDeleted();
        IEnumerable<TEntity> GetAllNotDeleted();
        IEnumerable<TEntity> FindIncludingDeleted(Expression<Func<TEntity, bool>> predicate);
        TEntity Add(TEntity entity);
        TEntity Edit(TEntity entity);
        void SetOriginalVersion(TEntity entity, Guid version);
        bool SoftDelete(int id);
        bool Restore(int id);
        bool IsExist(int id);
        int Count();
    }
}
