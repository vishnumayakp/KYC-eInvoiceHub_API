using KYC_eInvoiceHub.DataAccess.Enums;

namespace KYC_eInvoiceHub.Business.Services.Admin
{
    public class InvalidStatusTransitionException : Exception
    {
        public OverallStatus From { get; }
        public OverallStatus To { get; }

        public InvalidStatusTransitionException(OverallStatus from, OverallStatus to)
            : base($"Transition from '{from}' to '{to}' is not allowed.")
        {
            From = from;
            To = to;
        }
    }

    /// <summary>
    /// Single source of truth for supplier verification workflow status transitions.
    /// Approved and Rejected are terminal states.
    /// </summary>
    public static class VerificationStatusMachine
    {
        private static readonly IReadOnlyDictionary<OverallStatus, HashSet<OverallStatus>> AllowedTransitions =
            new Dictionary<OverallStatus, HashSet<OverallStatus>>
            {
                [OverallStatus.Draft] = new() { OverallStatus.FormSubmitted },
                [OverallStatus.FormCompleted] = new() { OverallStatus.FormSubmitted },
                [OverallStatus.FormSubmitted] = new()
                {
                    OverallStatus.FormSubmitted,
                    OverallStatus.UnderAdminReview
                },
                [OverallStatus.UnderAdminReview] = new()
                {
                    OverallStatus.FormSubmitted,
                    OverallStatus.AdditionalInformationRequired,
                    OverallStatus.Approved,
                    OverallStatus.Rejected
                },
                [OverallStatus.AdditionalInformationRequired] = new() { OverallStatus.FormSubmitted },
                [OverallStatus.Approved] = new(), // Terminal
                [OverallStatus.Rejected] = new()  // Terminal
            };

        public static bool IsTerminal(OverallStatus status) =>
            status is OverallStatus.Approved or OverallStatus.Rejected;

        public static bool CanTransition(OverallStatus from, OverallStatus to) =>
            AllowedTransitions.TryGetValue(from, out var allowed) && allowed.Contains(to);

        public static void EnsureTransition(OverallStatus from, OverallStatus to)
        {
            if (!CanTransition(from, to))
                throw new InvalidStatusTransitionException(from, to);
        }
    }
}
