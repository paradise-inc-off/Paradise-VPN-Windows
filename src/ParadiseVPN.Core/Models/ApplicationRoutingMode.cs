namespace ParadiseVPN.Core.Models;

/// <summary>
/// Defines how explicitly selected running applications are routed by Xray.
/// </summary>
public enum ApplicationRoutingMode
{
    /// <summary>Selected applications are explicitly sent through the VPN outbound.</summary>
    VpnAllowList = 0,

    /// <summary>Selected applications bypass the VPN and use the direct outbound.</summary>
    DirectBlockList = 1
}
