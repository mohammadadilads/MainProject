# Notifications setup

Run `Database/2026-07-29_NotificationsMachineLifecycle.sql` before deploying this version.

## Email

The webmail login URL is only a browser interface. Ask the mail host for the SMTP host, port, encryption mode, and whether SMTP AUTH is enabled. Do not store the password in `appsettings.json`.

For IIS, set these environment variables in the application pool/deployment environment (double underscores map to nested configuration):

```text
Notifications__AdminEmail=maintenance-admin@your-organization.example
Notifications__Smtp__Enabled=true
Notifications__Smtp__Host=<SMTP host supplied by the mail provider>
Notifications__Smtp__Port=587
Notifications__Smtp__UseSsl=true
Notifications__Smtp__Username=noreply@caretrackcmms.com
Notifications__Smtp__Password=<secret>
Notifications__Smtp__FromAddress=noreply@caretrackcmms.com
Notifications__Smtp__FromName=CareTrack CMMS
```

For local development, use .NET user-secrets:

```powershell
dotnet user-secrets init
dotnet user-secrets set "Notifications:Smtp:Enabled" "true"
dotnet user-secrets set "Notifications:Smtp:Host" "<SMTP host>"
dotnet user-secrets set "Notifications:Smtp:Port" "587"
dotnet user-secrets set "Notifications:Smtp:UseSsl" "true"
dotnet user-secrets set "Notifications:Smtp:Username" "noreply@caretrackcmms.com"
dotnet user-secrets set "Notifications:Smtp:Password" "<secret>"
dotnet user-secrets set "Notifications:Smtp:FromAddress" "noreply@caretrackcmms.com"
```

New reports go to the relevant active admins and the optional designated `AdminEmail`. Status changes go to the reporter and super administrators. Mail failures are logged and do not prevent report submission.

Every intended recipient gets a separate `EmailDeliveryLogs` database record. The record stores the complete sender, recipient, subject, HTML body, notification type, related report/machine IDs, attempt count, timestamps, status (`Sent`, `Failed`, or `Skipped`), and provider error. Administrators can inspect these records from **Email Logs** in the application menu.

## Scheduled alerts

The hosted reminder worker runs at application startup and every 24 hours. It creates in-app alerts and sends email for:

- PM due within `Notifications:PreventiveMaintenanceReminderDays`
- overdue PM
- warranty expiration within `Notifications:WarrantyReminderDays`

For reliable daily execution, configure IIS Application Initialization / Always Running so the application is not put to sleep.

## SMS

SMS settings are reserved under `Notifications:Sms`, but an SMS provider account, API format, recipient phone-number fields, and consent rules are required before SMS can be enabled. Email and in-app notifications work without an SMS provider.
