using System;
using System.Collections.Generic;
using System.Linq.Expressions;

namespace HossamFullAuth.Repositories.Interfaces
{
    public interface IRepository<TEntity> where TEntity : class
    {
        TEntity Get(int id);
        IEnumerable<TEntity> GetAll();
        IEnumerable<TEntity> GetAllNotDeleted();
        IEnumerable<TEntity> Find(Expression<Func<TEntity, bool>> predicate);
        TEntity Add(TEntity entity);
        TEntity Edit(TEntity entity);
        bool Remove(int id);
        bool IsExist(int id);
        int Count();
    }
}
