using Devolutions.Now.Policy.Api;
using Devolutions.Now.Policy.Client;
using MejiroGetUI.Core.Data;
using MejiroGetUI.Core.Logging;

namespace MejiroGetUI.PackageEngine.AgentBroker;

public static class BrokerClientFactory
{
    public static BrokerClient Create(
        Elevation requestedElevation,
        IBrokerTransport? transport = null)
    {
        return new BrokerClient(
            new BrokerClientOptions
            {
                Transport = transport,
                RequestedElevation = requestedElevation,
                EffectiveUser = GetEffectiveUser(),
                ClientExecutablePath = Environment.ProcessPath,
                ClientVersion = CoreData.VersionName,
            })
        {
            Trace = message => Logger.Info($"[AgentBroker] {message}"),
        };
    }

    internal static string GetEffectiveUser()
    {
        return string.IsNullOrWhiteSpace(Environment.UserDomainName)
            ? Environment.UserName
            : $"{Environment.UserDomainName}\\{Environment.UserName}";
    }
}
