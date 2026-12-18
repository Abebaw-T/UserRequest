# User Access Request System

## Password reset email configuration

Password reset links are sent by SMTP. Configure these environment variables before using the reset flow:

- `Email__SmtpHost`
- `Email__Port` (for example, `587`)
- `Email__Username`
- `Email__Password` (use a provider-issued app password where required)
- `Email__FromAddress`
- `Email__FromName` (optional)
- `Email__PublicBaseUrl` (the trusted public application origin, such as `https://access.example.com`)

Keep SMTP credentials out of source control. The reset token expires after 30 minutes and is stored only as a hash. Apply the database migration with `dotnet ef database update` before deploying this change.

On Render, `RENDER_EXTERNAL_URL` is used when `Email__PublicBaseUrl` is missing or points to localhost. In local development, links use the loopback origin handling the reset request (for example, `http://localhost:5264`), so the app must remain running on the same computer. For other production hosts, set `Email__PublicBaseUrl` to the externally reachable HTTPS origin; production localhost URLs are rejected.