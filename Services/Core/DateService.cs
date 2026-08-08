using System;

namespace HossamFullAuth.Services.Core
{
    public static class DateService
    {
        public static DateTime GetServerDateNow(this DateTime date)
        {
            int hours;
            try
            {
                int.TryParse(ApplicationService.ReadFromWebConfig("clock"), out hours);
            }
            catch (Exception)
            {
                hours = 0;
            }

            return DateTime.Now.AddHours(hours);
        }
    }
    public static class DateTimeExtensions
    {
        public static DateTime StartOfWeek(this DateTime dt, DayOfWeek startOfWeek)
        {
            int diff = (7 + (dt.DayOfWeek - startOfWeek)) % 7;
            return dt.AddDays(-1 * diff).Date;
        }
    }
}