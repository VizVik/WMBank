# WMBank deployment guide

AWS account access has been restored. EC2, S3 and SNS discovery is available. Comprehend and Bedrock inference remain restricted. The cloud commands below require separate approval. Use synthetic data only.

## Local development staff

After migrating the database, before starting the development API, run this in the same PowerShell terminal. Use distinct synthetic addresses and unique passwords. Skip existing accounts.

```powershell
$previousEncoding = $OutputEncoding
try {
    $OutputEncoding = [System.Text.UTF8Encoding]::new($false)
    foreach ($role in 'BankingOfficer','SupportAgent') {
        $account = Get-Credential -Message "New $role email and password"
        if (!$account) { throw 'Cancelled' }
        @($account.UserName, $account.GetNetworkCredential().Password) | dotnet run --project backend/WMBank.Api -- provision-staff $role
        if ($LASTEXITCODE) { throw "Check database, email, role and password policy for $role" }
    }
} finally {
    $OutputEncoding = $previousEncoding
    $account = $null
}
```

## Run the production image locally

PowerShell from the repository root with Docker Desktop running Linux containers. This creates a separate wmbank-production Compose project. Use an unused subnet or adjust both the configured proxy IP and web subnet if 172.29.241.0/24 overlaps. Ports 8088 and 8443 must be free.

```powershell
if (!(Test-Path .env.production)) {
    (Get-Content .env.production.example) -replace '^WM_DB_PASSWORD=$', ('WM_DB_PASSWORD=' + [guid]::NewGuid().ToString('N') + [guid]::NewGuid().ToString('N')) -replace '^WM_DB_ADMIN_PASSWORD=$', ('WM_DB_ADMIN_PASSWORD=' + [guid]::NewGuid().ToString('N') + [guid]::NewGuid().ToString('N')) | Set-Content -Encoding ascii .env.production
}
$dc = @('compose','--env-file','.env.production','-f','compose.production.yml')
docker @dc config --quiet
docker @dc build
docker @dc up -d --wait db
docker @dc run --rm api migrate
if ($LASTEXITCODE) { throw 'Migration failed' }
docker @dc up -d --wait
docker @dc ps
```

Open https://localhost:8443/login. Caddy uses its local CA for localhost. For a trusted local check without modifying Windows trust, export only the public root and scope trust to a temporary Node process.

```powershell
docker @dc cp proxy:/data/caddy/pki/authorities/local/root.crt "$env:TEMP\wmbank-local.crt"
$env:NODE_EXTRA_CA_CERTS = "$env:TEMP\wmbank-local.crt"
node -e "Promise.all(['live','ready'].map(async x=>{const r=await fetch('https://localhost:8443/api/health/'+x); console.log(x,r.status,await r.text())}))"
Remove-Item Env:NODE_EXTRA_CA_CERTS
docker @dc stop
docker @dc up -d --wait
docker @dc down
```

Down preserves named volumes. Never use the volume deletion option on a database you intend to keep. Keep both generated passwords safe. PostgreSQL initialization runs only on a fresh volume. Changing a file later does not rotate database passwords. The production database starts empty apart from migrations, product seeds and roles. Existing development staff accounts and files are not copied. Production ignores Development demo settings. Use the one-time command below before a hosted staff walkthrough. Do not enable public role selection or run the public site in Development.

## Provision production staff

Start the API and wait for it to become healthy before provisioning. The hosted API uses a fixed Docker address for the metadata firewall. Compose run tries to allocate that address a second time. Use exec to start the Identity command inside the existing container. This keeps the web server running.

Existing hosted reviewer accounts are provisioned. For the local production preview, use the following PowerShell block in the terminal with the same $dc settings. Keep host and Docker access restricted. The API reads two lines from standard input. Use distinct synthetic addresses and unique 12–128 character passwords with upper and lower case, a digit and a symbol. Avoid transcripts and shared terminals.

```powershell
$previousEncoding = $OutputEncoding
try {
    $OutputEncoding = [System.Text.UTF8Encoding]::new($false)
    foreach ($role in 'BankingOfficer','SupportAgent') {
        $account = Get-Credential -Message "New $role email and password"
        if (!$account) { throw 'Cancelled' }
        @($account.UserName, $account.GetNetworkCredential().Password) | docker @dc exec -T api dotnet WMBank.Api.dll provision-staff $role
        if ($LASTEXITCODE) { throw "Check database, email, role and password policy for $role" }
    }
} finally {
    $OutputEncoding = $previousEncoding
    $account = $null
}
```

A matching account retains its original password. A conflicting role fails. Sign in through /login to verify each account. This is a bootstrap mechanism only. It does not rotate credentials or grant public users privileges.

## How the deployment works

- Multi-stage builds compile React and .NET. Only published artifacts and the runtime are in the API image. The proxy is a separate Caddy target. An allowlist excludes credentials, local KYC and developer output from the build context.
- Only the proxy publishes ports. Caddy terminates TLS, overwrites forwarding information and passes requests to api:8080. ASP.NET accepts one hop from the configured proxy IP. Keep the web network private to these services. Unmatched API requests return HTTP errors. React handles other routes.
- The app runs unprivileged on a read-only root with temporary storage in /tmp. The proxy uses UID 10001. Both drop Linux capabilities. PostgreSQL is isolated on an internal network and runs the server as postgres. The portal login has schema creation rights for migrations but no superuser, role creation or database creation rights. Separate runtime and migration credentials before production use.
- Keys, local files, PostgreSQL and proxy certificates each use persistent volumes. Protect volumes, especially unencrypted data-protection keys and CA material, with host access controls, encrypted EBS and encrypted backups. A stable key ring and application name keep cookies usable across recreations. Environment secrets are visible to privileged Docker operators. Restrict the external env file and never attach expanded Compose output to reports.
- Before an upgrade, back up PostgreSQL, keys and documents together. Stop writes, review generated migration SQL, build the new image, run the migration job once, then start and check both probes. First installation may log a missing EF history table before it is created. Check the migration exit code and schema. Restore compatible backups if a migration fails. No automatic downgrade is attempted.

## Hosted assessment operations

The approved environment uses profile YOUR_PROFILE in ap-south-1. Verify identity and Free Plan status before infrastructure changes. Stop on plan changes, insufficient credits or upgrade requirements.

```powershell
aws freetier get-account-plan-state --profile YOUR_PROFILE --region us-east-1
```

- One Canonical Ubuntu 24.04 x86-64 t3.small runs in Standard credit mode on encrypted 16 GiB gp3. Use a single automatic IPv4, TCP 80 and 443, and SSH restricted to the operator's current IPv4. Update DuckDNS if the address changes. Do not expose database or application ports.
- The instance profile trusts EC2. Use only CheckPrivateBucket, PrivateDocumentsOnly and OperationalSignalOnly from the [example policy](iam-runtime.example.json) with exact resource ARNs. No AI service permissions. IMDSv2 is required with hop limit 2. A Docker firewall rule limits container access to the API's fixed address.
- S3 uses enforced ownership, all public access blocks, SSE-S3 and an HTTPS-only policy. The standard SNS topic has no subscriptions. A publish receipt confirms acceptance only. The inbox is authoritative.
- Build locally for linux/amd64, transfer the API and proxy images over pinned SSH and verify checksums. The host runs Docker Engine and Compose from [Docker's Ubuntu repository](https://docs.docker.com/engine/install/ubuntu/). Keep the deployment files separate from the local database, KYC and .env.
- The host-only wrapper reads a private environment file (mode 600) and layers host.yml over compose.production.yml. The override bounds container logs, pins the API network address and mounts the verified frontend build from ./ui-v2 read-only at /app/wwwroot. Registration and editable KYC forms contain the synthetic-data reminders. Refresh the entire frontend directory together on upgrades, or remove the override when a new API image contains the matching assets. Never print expanded configuration.
- Use AI__Provider=Groq with openai/gpt-oss-20b and a private server-only GROQ_API_KEY. Storage__Provider=S3 and SNS__Enabled=true use the dedicated Mumbai resources. The host publishes 80 and 443 through Caddy. Keep operator accounts and credentials outside Git.

On the existing host, use these commands for startup and checks.

```bash
cd ~/wmbank
./dc up -d --wait --no-build
./dc ps
curl -fsS https://wmbank.duckdns.org/api/health/live
curl -fsS https://wmbank.duckdns.org/api/health/ready
```

For a planned API restart use `./dc restart api` and repeat the checks. For reviewed migrations, `./dc run --rm -T api migrate` is for first installation before the fixed-IP API is running. Never start a second container on the active API address. The initial production database was created separately from development.

Estimated usage at light traffic is about USD 0.71 per day or USD 21.24 per 30 days. Check the actual credit balance and [Free Plan alerts](https://docs.aws.amazon.com/awsaccountbilling/latest/aboutv2/tracking-free-tier-usage.html). Alerts do not enforce a spending cap. A single host has no automatic failover. Termination deletes the database and local volumes. Follow the private inventory for retirement after explicit approval.

### Verified hosted workflow

The public walkthrough verified registration, login, profile editing, private KYC uploads, approval and rejection timelines, both inbox outcomes and document access restrictions. The existing assigned ticket returned all four Groq outputs. The agent reviewed and submitted the draft manually (HTTP 204). Reloading preserved the customer message and assisted reply. The API and database confirmed resolution. SNS publishing was verified separately without a subscriber.

Use the existing agent account for support checks. A healthy API does not prove inference works. Check all four fields on a synthetic ticket and verify the reply after a manual send.

## Changing from local storage to S3

Freeze writes, back up PostgreSQL and private files, then enumerate only the current Documents.StorageKey values using an authorized offline operator. Check that each key is a 32-character GUID and its file matches stored length. Copy each file to kyc/<same key> with SSE-S3 and no public ACL. Use a separate operator for inventory and verify counts and checksums without logging content. The runtime has no list permission. Keep database keys unchanged. Set Storage__Provider=S3, Storage__Bucket and Storage__Region, recreate the API and test role-checked downloads. Keep the original files private until rollback and retention requirements are satisfied. Reconcile any new writes before switching back. No migration, dual-write or deletion runs automatically. Ambiguous write failures may leave objects for reconciliation.

## Shutdown and cleanup after approval

Stop only the intended project. Retain backups and check that no other workload depends on the resources. Stopped EC2 still incurs storage costs. Termination can delete all local data. Only after verifying backups and explicit deletion approval use the relevant commands below. A nonempty bucket requires a separate approved retention and deletion procedure.

```bash
export AWS_PROFILE=YOUR_PROFILE AWS_REGION=ap-south-1
# Stop the stack on the host with ~/wmbank/dc down before using the operator CLI.
aws ec2 stop-instances --instance-ids "$INSTANCE_ID"
# Optional final retirement after separate approval
aws ec2 terminate-instances --instance-ids "$INSTANCE_ID"
aws ec2 wait instance-terminated --instance-ids "$INSTANCE_ID"
aws sns delete-topic --topic-arn "$TOPIC_ARN"
aws s3api delete-bucket --bucket "$BUCKET"
aws iam remove-role-from-instance-profile --instance-profile-name WMBankRuntime --role-name WMBankRuntime
aws iam delete-instance-profile --instance-profile-name WMBankRuntime
aws iam delete-role-policy --role-name WMBankRuntime --policy-name Portal
aws iam delete-role --role-name WMBankRuntime
aws logout --profile YOUR_PROFILE
```

Check unused volumes, snapshots, security groups, DNS, public IP allocations, subscriptions, log groups and billing after cleanup.
