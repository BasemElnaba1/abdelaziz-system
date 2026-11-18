namespace HossamFullAuth.Models;

public interface IConcurrencyTracked
{
    Guid Version { get; set; }
}
