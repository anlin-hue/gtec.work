namespace GTec.Application.Common.Validation
{
    public static class NumberRangeValidator
    {
        public static void ThrowIfNegative(decimal? value, string fieldName)
        {
            if (value.HasValue && value.Value < 0m)
            {
                throw new InvalidOperationException($"{fieldName}不可小於 0。");
            }
        }

        public static void ThrowIfNegative(decimal value, string fieldName)
        {
            if (value < 0m)
            {
                throw new InvalidOperationException($"{fieldName}不可小於 0。");
            }
        }

        public static void ThrowIfNegative(int? value, string fieldName)
        {
            if (value.HasValue && value.Value < 0)
            {
                throw new InvalidOperationException($"{fieldName}不可小於 0。");
            }
        }

        public static void ThrowIfOutOfRange(decimal? value, decimal min, decimal max, string fieldName)
        {
            if (value.HasValue && (value.Value < min || value.Value > max))
            {
                throw new InvalidOperationException($"{fieldName}必須介於 {min} 到 {max}。");
            }
        }
    }
}
