namespace Localization.Shared
{
    // Compatibility placeholder for the resource keys referenced by the legacy
    // view models. TODO: Replace with a real .resx resource provider.
    public static class Resource
    {
        public static string RequiredFieldValidation => "{0} is required.";
        public static string RangeValidation => "{0} must be between {1} and {2}.";
        public static string DateValidation => "{0} must be a valid date.";
        public static string FloorValidation => "{0} must be a floor number, G, or M.";
        public const string NotInPastValidation = "NotInPastValidation";
        public static string EmailAddressValidation => "{0} must be a valid email address.";
        public const string PhoneValidation = "PhoneValidation";
    }
}
