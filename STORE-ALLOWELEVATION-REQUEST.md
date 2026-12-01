# Request for Microsoft Store allowElevation approval

Send this message to `reportapp@microsoft.com` before submitting the package. Replace every value in angle brackets.

```text
Subject: Restricted capability review request — allowElevation — Paradise VPN

Hello Microsoft Store team,

I am requesting pre-approval for the restricted MSIX capability
"allowElevation" for Paradise VPN.

Partner Center product name: Paradise VPN
Partner Center Product ID: <PRODUCT ID>
Package Identity Name: <IDENTITY NAME>
Developer account type: Individual

Paradise VPN is a native Windows 11 VPN client. The main application always
starts unelevated at medium integrity. Elevation is never requested on app
startup, sign-in, registration, browsing locations, subscription management,
or payment.

UAC is requested only after the user explicitly presses Connect. The package
then starts a separate ParadiseVPN.Tunnel.exe helper whose embedded Win32
manifest declares requireAdministrator. The helper performs only the privileged
network operations required to create the Xray/Wintun TUN interface, configure
routes and DNS, and restore the network state on disconnect. The main UI and
account/API code remain in the unelevated process. Communication with the helper
uses a per-session authenticated named pipe.

The helper does not install a persistent Windows service, does not bypass UAC,
does not start silently, and does not elevate arbitrary commands or user input.
The package includes the signed upstream Wintun runtime and the Xray runtime.
The user can cancel the UAC prompt, disconnect at any time, and uninstall the
application from Windows Settings.

Privacy policy: <HTTPS PRIVACY POLICY URL>
Support page or email: <SUPPORT URL OR EMAIL>

Please let me know what additional technical evidence or test instructions are
required for approval.

Kind regards,
<LEGAL NAME>
Paradise VPN
```
