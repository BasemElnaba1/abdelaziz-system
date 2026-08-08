namespace HossamFullAuth.Models.Log
{
    // Return-type placeholder for bank account history.
    // TODO: Define full properties once the account-history schema is decided.
    public class BankAccountLog
    {
        public int Id { get; set; }
        public int BankAccountId { get; set; }
        public string Description { get; set; }
        public System.DateTime Date { get; set; }
    }
}
