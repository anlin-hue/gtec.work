using System.ComponentModel.DataAnnotations;

namespace GTec.Application.Common.Validation
{
    public static class DateRangeValidator
    {
        public static ValidationResult? Validate(DateTime? start, DateTime? end, string startName, string endName, string endMemberName)
        {
            if (start.HasValue && end.HasValue && start.Value.Date > end.Value.Date)
            {
                return new ValidationResult($"{startName}不可晚於{endName}。", new[] { endMemberName });
            }

            return null;
        }

        public static void ThrowIfInvalid(DateTime? start, DateTime? end, string startName, string endName)
        {
            if (start.HasValue && end.HasValue && start.Value.Date > end.Value.Date)
            {
                throw new InvalidOperationException($"{startName}不可晚於{endName}。");
            }
        }

        public static void ThrowIfEndNotAfter(DateTime? start, DateTime? end, string startName, string endName)
        {
            if (start.HasValue && end.HasValue && end.Value.Date <= start.Value.Date)
            {
                throw new InvalidOperationException($"{endName}必須晚於{startName}。");
            }
        }
    }
}
