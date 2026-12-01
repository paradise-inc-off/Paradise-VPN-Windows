# Microsoft Store certification notes

Replace every value in angle brackets before pasting this into Partner Center.

```text
Paradise VPN is a native Windows 11 VPN client.

Test account
Email: <TEMPORARY TEST EMAIL>
Password: <TEMPORARY TEST PASSWORD>
The account has an active subscription and access to every test location.

Restricted capability: allowElevation
Pre-approval/reference number: <REFERENCE OR "REQUEST SENT ON YYYY-MM-DD">

The main ParadiseVPN.exe process starts unelevated. UAC is requested only after
the tester explicitly presses Connect. The elevated ParadiseVPN.Tunnel.exe
helper is required to create the Xray/Wintun TUN adapter and configure routes
and DNS. Cancelling UAC leaves the application disconnected and fully usable.
Disconnect restores the normal network configuration.

Suggested test flow
1. Sign in with the test account.
2. Open Locations and choose Automatic or any listed country.
3. Return to Home and press Connect.
4. Approve the Windows UAC prompt.
5. Verify that the UI reports Connected and network traffic uses the VPN.
6. Press Disconnect and verify that normal connectivity is restored.

Telegram login and Telegram Stars are optional external flows. YooKassa is the
default bank-card payment method. No purchase is required to test the supplied
account.

The package contains the Xray runtime and the signed upstream Wintun runtime.
It does not install a persistent service and does not request elevation at app
startup. Russian and English interfaces are available in Settings.

Privacy policy: <HTTPS PRIVACY POLICY URL>
Support: <SUPPORT URL OR EMAIL>
```
