using System;
using System.Collections.Generic;
using System.Text;

namespace KidEarn.Domain.Interfaces
{
    public interface IPayoutService
    {
        Task<(bool Success, string? ErrorMessage)> UpdateDailyPayoutLimitAsync(
        string childIdentityUserId, decimal? newLimit, CancellationToken cancellationToken = default);

        Task<(bool Success, string? ErrorMessage)> RequestDailyPocketPayoutAsync(
            string childIdentityUserId, CancellationToken cancellationToken = default);

        Task<(bool Success, string? ErrorMessage)> CreateOneTimePayoutRequestAsync(
            string childIdentityUserId, decimal amount, string purpose, CancellationToken cancellationToken = default);

        Task<(bool Success, string? ErrorMessage)> ApproveRequestAsync(
            int requestId, int parentFamilyId, CancellationToken cancellationToken = default);

        Task<(bool Success, string? ErrorMessage)> RejectRequestAsync(
            int requestId, int parentFamilyId, string? reason, CancellationToken cancellationToken = default);
    }
}
