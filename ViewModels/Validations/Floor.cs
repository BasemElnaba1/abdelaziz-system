using System.ComponentModel.DataAnnotations;

namespace HossamFullAuth.ViewModels.Validations
{
    public class Floor : ValidationAttribute
    {
        public override bool IsValid(object value)
        {
            // ReSharper disable once RedundantNullableTypeMark
            var val = value as string;
            var flag = false;

            if (int.TryParse(val, out _))
            {
                return true;
            }
            else
            {

                val = val?.ToLower();
                switch (val)
                {
                    case "g":
                    case "m":
                        flag = true;
                        break;
                }
            }


            return flag;
        }
    }
}