# WMBank deployment guide · 6A

The AWS account is awaiting verification recovery. No resources, account changes, inference calls or SNS deliveries are authorized in 6A. The cloud commands below are a runbook for **after recovery and explicit approval**. Use only synthetic test data. Keep development separate.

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

After migrations, from a trusted operator terminal with the same $dc settings, run once per new account. Keep host and Docker access restricted. The API reads two lines from standard input. Use distinct synthetic addresses and unique 12–128 character passwords with upper and lower case, a digit and a symbol. Avoid transcripts and shared terminals.

```powershell
$previousEncoding = $OutputEncoding
try {
    $OutputEncoding = [System.Text.UTF8Encoding]::new($false)
    foreach ($role in 'BankingOfficer','SupportAgent') {
        $account = Get-Credential -Message "New $role email and password"
        if (!$account) { throw 'Cancelled' }
        @($account.UserName, $account.GetNetworkCredential().Password) | docker @dc run --rm -T api provision-staff $role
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

## After account recovery and approval only

1. Use the existing verified AWS account, MFA and a temporary session. Check budget, credits, billing permissions and actual service availability. Do not create permanent keys. AWS CLI v2.32+ supports [console login](https://docs.aws.amazon.com/cli/latest/userguide/cli-configure-sign-in.html). Example shell commands below use Bash. Review every placeholder first.
2. Select ap-south-1. Confirm a Converse-compatible model and inference profile, all routed regions, onboarding and Marketplace terms. Review [Bedrock access](https://docs.aws.amazon.com/bedrock/latest/userguide/model-access.html) and [model card](https://docs.aws.amazon.com/bedrock/latest/userguide/model-card-anthropic-claude-haiku-4-5.html). A candidate India profile is in.anthropic.claude-haiku-4-5-20251001-v1:0. Availability for this account is unverified. Do not activate a paid model without approval.
3. Create a dedicated private bucket with Block Public Access, owner-enforced ownership, default SSE-S3 and a bucket policy denying non-TLS access. Use a separate operator identity to manage policy, verify the bucket and handle migration. Add an optional restricted standard SNS topic only if approved. Never subscribe customer addresses to a shared operational topic.

```bash
export AWS_REGION=ap-south-1 AWS_PROFILE=wmbank
aws login --profile wmbank
aws sts get-caller-identity
aws bedrock get-inference-profile --inference-profile-identifier "$PROFILE_ID"
aws s3api create-bucket --bucket "$BUCKET" --create-bucket-configuration LocationConstraint=ap-south-1 --object-ownership BucketOwnerEnforced
aws s3api put-public-access-block --bucket "$BUCKET" --public-access-block-configuration BlockPublicAcls=true,IgnorePublicAcls=true,BlockPublicPolicy=true,RestrictPublicBuckets=true
aws s3api put-bucket-encryption --bucket "$BUCKET" --server-side-encryption-configuration '{"Rules":[{"ApplyServerSideEncryptionByDefault":{"SSEAlgorithm":"AES256"}}]}'
aws s3api get-public-access-block --bucket "$BUCKET"
# Optional operational topic
aws sns create-topic --name wmbank-operations
```

4. Copy [runtime permissions](iam-runtime.example.json) outside Git. Replace all placeholders with the verified bucket, account, profile and exact model ARNs returned by the profile lookup. Include every allowed destination, including a separate sentiment model if selected. Remove unused SNS or Comprehend statements. DetectSentiment is region-constrained with wildcard resource since it has no per-ticket IAM resource. For direct model invocation replace the two profile statements with only the exact supported model ARN. Validate policies with IAM Access Analyzer. The instance role cannot provision infrastructure. See [EC2 trust](iam-trust.example.json).

```bash
aws iam create-role --role-name WMBankRuntime --assume-role-policy-document file://docs/iam-trust.example.json
aws iam put-role-policy --role-name WMBankRuntime --policy-name Portal --policy-document file://runtime.json
aws iam create-instance-profile --instance-profile-name WMBankRuntime
aws iam add-role-to-instance-profile --instance-profile-name WMBankRuntime --role-name WMBankRuntime
```

5. Use one x86 Ubuntu LTS instance, for example t3.medium for builds and PostgreSQL, in an existing public subnet with encrypted gp3 root storage. Allow inbound TCP 80 and 443, SSH only from a trusted operator IP if needed, no other inbound ports. Never publish 5432 or 8080. Require IMDSv2. A [metadata hop limit](https://docs.aws.amazon.com/AWSEC2/latest/UserGuide/configuring-instance-metadata-options.html) of 2 can support bridged containers. Limit metadata reachability to the API container using tested host firewall rules before attaching the role. Other containers on the instance are part of the same trust boundary.

```bash
aws ec2 run-instances --image-id "$AMI" --instance-type t3.medium --count 1 --subnet-id "$SUBNET" --security-group-ids "$SECURITY_GROUP" --key-name "$SSH_KEY_NAME" --associate-public-ip-address --iam-instance-profile Name=WMBankRuntime --metadata-options HttpTokens=required,HttpPutResponseHopLimit=2 --block-device-mappings '[{"DeviceName":"/dev/sda1","Ebs":{"VolumeType":"gp3","VolumeSize":30,"Encrypted":true,"DeleteOnTermination":true}}]' --tag-specifications 'ResourceType=instance,Tags=[{Key=Name,Value=WMBank}]'
```

6. Verify the AMI root device name and SSH method before launch. Point a controlled DNS hostname to the instance. Install Docker Engine with Compose v2+ from the official [Ubuntu instructions](https://docs.docker.com/engine/install/ubuntu/). Transfer a reviewed source archive without secrets. Use a protected file outside the checkout for credentials. Start in Mock and Local mode with SNS off. Caddy obtains a public certificate only when DNS and public ports work. Ensure a public address change after restart is reflected in DNS.

```bash
umask 077
# First install only. Never overwrite existing database credentials.
test ! -e "$HOME/wmbank.env" && sed -e "s/^WM_DB_PASSWORD=.*/WM_DB_PASSWORD=$(openssl rand -hex 32)/" -e "s/^WM_DB_ADMIN_PASSWORD=.*/WM_DB_ADMIN_PASSWORD=$(openssl rand -hex 32)/" -e "s/^SITE_HOST=.*/SITE_HOST=$DOMAIN/" -e 's/^BIND_ADDRESS=.*/BIND_ADDRESS=0.0.0.0/' -e 's/^HTTP_PORT=.*/HTTP_PORT=80/' -e 's/^HTTPS_PORT=.*/HTTPS_PORT=443/' .env.production.example > "$HOME/wmbank.env"
dc=(docker compose --env-file "$HOME/wmbank.env" -f compose.production.yml)
"${dc[@]}" config --quiet && "${dc[@]}" build && "${dc[@]}" up -d --wait db && "${dc[@]}" run --rm api migrate && "${dc[@]}" up -d --wait
curl -fsS "https://$DOMAIN/api/health/live"
curl -fsS "https://$DOMAIN/api/health/ready"
```

7. Test login, CSRF, uploads and a restart with synthetic records. Configure S3, AI and optional SNS separately in the protected file. Recreate the API after each change. After explicit inference approval, verify an English synthetic ticket, actual provider provenance, scoring behavior, policy grounding and manual sending. Confirm the in-app inbox still works with SNS unavailable. See [AI configuration](ai-assistant.md). No AWS credentials are mounted into production containers.
8. Prefer short-retention JSON logs with Docker rotation. If CloudWatch is later enabled, create a dedicated log group, use a short retention period and grant only CreateLogStream and PutLogEvents on its streams. Keep PII, secrets and payloads out. Track EC2 hours, EBS, public IPv4, egress, S3 operations, model tokens, Comprehend, SNS and logging charges. One host avoids a NAT gateway, orchestrator and load balancer but is a single failure domain. There is no HA, automatic failover or managed database backup.

## Changing from local storage to S3

Freeze writes, back up PostgreSQL and private files, then enumerate only the current Documents.StorageKey values using an authorized offline operator. Check that each key is a 32-character GUID and its file matches stored length. Copy each file to kyc/<same key> with SSE-S3 and no public ACL. Use a separate operator for inventory and verify counts and checksums without logging content. The runtime has no list permission. Keep database keys unchanged. Set Storage__Provider=S3, Storage__Bucket and Storage__Region, recreate the API and test role-checked downloads. Keep the original files private until rollback and retention requirements are satisfied. Reconcile any new writes before switching back. No migration, dual-write or deletion runs automatically. Ambiguous write failures may leave objects for reconciliation.

## Shutdown and cleanup after approval

Stop only the intended project. Retain backups and check that no other workload depends on the resources. Stopped EC2 still incurs storage costs. Termination can delete all local data. Only after verifying backups and explicit deletion approval use the relevant commands below. A nonempty bucket requires a separate approved retention and deletion procedure.

```bash
"${dc[@]}" down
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
aws logout --profile wmbank
```

Check unused volumes, snapshots, security groups, DNS, public IP allocations, subscriptions, log groups and billing after cleanup.
