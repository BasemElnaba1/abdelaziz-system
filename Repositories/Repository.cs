using HossamFullAuth.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using HossamFullAuth.Repositories.Interfaces;

namespace HossamFullAuth.Repositories
{
    public class Repository<TEntity> : IRepository<TEntity> where TEntity : BaseModel
    {
        // ReSharper disable once InconsistentNaming
        protected readonly DbContext _context;

        // ReSharper disable once InconsistentNaming
        protected readonly DbSet<TEntity> entities;
        public Repository(DbContext context)
        {
            _context = context;
            entities = _context.Set<TEntity>();
       
        }
        public TEntity Get(int id)
        {
            return entities.FirstOrDefault(entity => entity.Id == id && !entity.IsDeleted);
        }

        public IEnumerable<TEntity> GetAllIncludingDeleted()
        {
            return entities.ToList();
        }

        public IEnumerable<TEntity> GetAllNotDeleted()
        {
            return entities.AsNoTracking().Where(ww => !ww.IsDeleted).ToList();
        }

        public IEnumerable<TEntity> FindIncludingDeleted(Expression<Func<TEntity, bool>> predicate)
        {
            return entities.Where(predicate).ToList();
        }

        public TEntity Add(TEntity entity)
        {
            entities.Add(entity);
            return entity;
        }

        public TEntity Edit(TEntity entity)
        {
            entity.UpdatedDate = DateTime.Now;
            _context.Entry(entity).State = EntityState.Modified;
            return entity;
        }

        public void SetOriginalVersion(TEntity entity, Guid version)
        {
            if (entity is not IConcurrencyTracked)
                throw new InvalidOperationException($"{typeof(TEntity).Name} is not concurrency tracked.");

            _context.Entry(entity).Property(nameof(IConcurrencyTracked.Version)).OriginalValue = version;
        }

        public bool SoftDelete(int id)
        {
            var entity = entities.Find(id);
            if (entity != null && !entity.IsDeleted)
            {
                entity.IsDeleted = true;
                entity.UpdatedDate = DateTime.Now;

                _context.Entry(entity).State = EntityState.Modified;

                return true;
            }
            return false;
        }

        public bool Restore(int id)
        {
            var entity = entities.Find(id);
            if (entity != null && entity.IsDeleted)
            {
                entity.IsDeleted = false;
                entity.UpdatedDate = DateTime.Now;
                _context.Entry(entity).State = EntityState.Modified;
                return true;
            }

            return false;
        }

        public bool IsExist(int id)
        {
            return entities.Any(c => c.Id == id && c.IsDeleted == false);
        }

        public int Count()
        {
            return entities.Count(c => !c.IsDeleted);
        }
    }
}
