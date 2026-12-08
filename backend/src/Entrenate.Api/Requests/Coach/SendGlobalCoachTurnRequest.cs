namespace Entrenate.Api.Requests.Coach
{
    public sealed record SendGlobalCoachTurnRequest(
        string ClientTurnId,
        string Message);
}
