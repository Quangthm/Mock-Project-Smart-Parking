using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using SmartParking.UserService.Domain.Entities;

namespace UserService.Persistence
{
    public partial class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
        }

        public DbSet<User> Users { get; set; } = null!;
        public DbSet<Account> Accounts { get; set; } = null!;
        public DbSet<Role> Roles { get; set; } = null!;
        public DbSet<AuthSession> AuthSessions { get; set; } = null!;
        public DbSet<RotatedSessionProof> RotatedSessionProofs { get; set; } = null!;
        public DbSet<DriverRegistration> DriverRegistrations { get; set; } = null!;
        public DbSet<OwnerApplication> OwnerApplications { get; set; } = null!;
        public DbSet<OperatorGrant> OperatorGrants { get; set; } = null!;
        public DbSet<AuthChallenge> AuthChallenges { get; set; } = null!;
        public DbSet<WorkflowDelivery> WorkflowDeliveries { get; set; } = null!;
        public DbSet<MfaCredential> MfaCredentials { get; set; } = null!;
        public DbSet<MfaRecoveryCode> MfaRecoveryCodes { get; set; } = null!;
        public DbSet<RegisteredVehicle> RegisteredVehicles { get; set; } = null!;
        public DbSet<UserAccessAuditEvent> UserAccessAuditEvents { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            ConfigureMedia(modelBuilder);
            ConfigureVehicleClaims(modelBuilder);
            // Keep framework entities/mappings exact; the reviewed SQL script is generated from this model.
            modelBuilder.AddTransactionalOutboxEntities();
            modelBuilder.Entity<AccountAccessDecision>(entity =>
            {
                entity.ToTable("account_access_decisions");
                entity.HasKey(x => x.Id);
                entity.HasIndex(x => x.WorkflowId).IsUnique();
                foreach (var property in entity.Metadata.GetProperties())
                    property.SetColumnName(System.Text.RegularExpressions.Regex.Replace(property.Name, "(?<!^)([A-Z])", "_$1").ToLowerInvariant());
            });
            modelBuilder.Entity<RotatedSessionProof>(entity =>
            {
                entity.ToTable("rotated_session_proofs");
                entity.HasKey(e => e.AccessTokenId);
                entity.Property(e => e.AccessTokenId).HasColumnName("access_token_id");
                entity.Property(e => e.SessionId).HasColumnName("session_id");
                entity.Property(e => e.UserId).HasColumnName("user_id");
                entity.Property(e => e.TokenHash).HasColumnName("token_hash");
                entity.Property(e => e.AccessExpiresAt).HasColumnName("access_expires_at");
                entity.HasOne<AuthSession>().WithMany().HasForeignKey(e => e.SessionId).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne<User>().WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
            });
            MapWorkflow<AuthChallenge>(modelBuilder, "auth_challenges", "Id");
            MapWorkflow<WorkflowDelivery>(modelBuilder, "workflow_deliveries", "Id");
            MapWorkflow<MfaCredential>(modelBuilder, "mfa_credentials", "UserId");
            MapWorkflow<MfaRecoveryCode>(modelBuilder, "mfa_recovery_codes", "Id");
            modelBuilder.Entity<MfaRecoveryCode>().HasIndex(code => new { code.UserId, code.CodeHash }).IsUnique();
            modelBuilder.Entity<RegisteredVehicle>(entity=>
            {
                entity.ToTable("vehicles");entity.HasKey(v=>v.Id);
                entity.Property(v=>v.Id).HasColumnName("id");
                entity.Property(v=>v.AccountId).HasColumnName("account_id");
                entity.Property(v=>v.RawPlate).HasColumnName("original_plate").HasMaxLength(30);
                entity.Property(v=>v.CanonicalPlate).HasColumnName("normalized_plate").HasMaxLength(20);
                entity.Property(v=>v.VehicleType).HasColumnName("vehicle_type");
                entity.Property(v=>v.ImageReference).HasColumnName("image_url");
                entity.Property(v=>v.ImageAssetId).HasColumnName("image_asset_id");
                entity.HasOne<MediaAsset>().WithMany().HasForeignKey(v=>v.ImageAssetId).OnDelete(DeleteBehavior.Restrict);
                entity.Property(v=>v.CreatedAt).HasColumnName("created_at");
                entity.Property(v=>v.UpdatedAt).HasColumnName("updated_at");
                entity.Property(v=>v.DeletedAt).HasColumnName("deleted_at");
                entity.HasOne<Account>().WithMany().HasForeignKey(v=>v.AccountId).OnDelete(DeleteBehavior.SetNull);
            });

            modelBuilder.Entity<OperatorGrant>(entity =>
            {
                entity.ToTable("operator_grants");
                entity.HasKey(e => e.AccountId);
                entity.Property(e => e.AccountId).HasColumnName("account_id");
                entity.Property(e => e.CreatedBy).HasColumnName("created_by");
                entity.Property(e => e.CreatedAt).HasColumnName("created_at");
                entity.HasOne(e => e.Account).WithOne().HasForeignKey<OperatorGrant>(e => e.AccountId);
                entity.HasOne<User>().WithMany().HasForeignKey(e => e.CreatedBy).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<OwnerApplication>(entity =>
            {
                entity.ToTable("owner_applications");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasColumnName("id");
                entity.Property(e => e.UserId).HasColumnName("user_id");
                entity.Property(e => e.LotSetupJson).HasColumnName("lot_setup").HasColumnType("jsonb");
                entity.Property(e => e.SetupTokenHash).HasColumnName("setup_token_hash");
                entity.Property(e => e.SetupTokenExpiresAt).HasColumnName("setup_token_expires_at");
                entity.Property(e => e.ApprovalRequestedBy).HasColumnName("approval_requested_by");
                entity.Property(e => e.BusinessName).HasColumnName("business_name").HasMaxLength(255);
                entity.Property(e => e.LotType).HasColumnName("lot_type").HasMaxLength(30);
                entity.Property(e => e.Status).HasColumnName("status").HasMaxLength(20);
                entity.Property(e => e.SubmittedAt).HasColumnName("submitted_at");
                entity.Property(e => e.ReviewedAt).HasColumnName("reviewed_at");
                entity.Property(e => e.ReviewedBy).HasColumnName("reviewed_by");
                entity.Property(e => e.ReviewNote).HasColumnName("review_note").HasMaxLength(2000);
                entity.HasIndex(e => e.UserId).IsUnique();
                entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId);
                entity.HasOne<User>().WithMany().HasForeignKey(e => e.ReviewedBy);
            });

            modelBuilder.Entity<DriverRegistration>(entity =>
            {
                entity.ToTable("driver_registrations");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasColumnName("id");
                entity.Property(e => e.UserId).HasColumnName("user_id");
                entity.Property(e => e.Channel).HasColumnName("channel");
                entity.Property(e => e.CodeHash).HasColumnName("code_hash");
                entity.Property(e => e.ExpiresAt).HasColumnName("expires_at");
                entity.Property(e => e.ResendAvailableAt).HasColumnName("resend_available_at");
                entity.Property(e => e.FailedAttempts).HasColumnName("failed_attempts");
                entity.Property(e => e.LockedUntil).HasColumnName("locked_until");
                entity.Property(e => e.VerifiedAt).HasColumnName("verified_at");
                entity.HasIndex(e => e.UserId).IsUnique();
                entity.HasOne<User>().WithMany().HasForeignKey(e => e.UserId);
            });

            modelBuilder.Entity<User>(entity =>
            {
                entity.ToTable("users");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasColumnName("id");
                entity.Property(e => e.Phone).HasColumnName("phone");
                entity.Property(e => e.Email).HasColumnName("email");
                entity.Property(e => e.PasswordHash).HasColumnName("password_hash");
                entity.Property(e => e.FullName).HasColumnName("full_name");
                entity.Property(e => e.AccessVersion).HasColumnName("access_version");
                entity.Property(e => e.CompanyName).HasColumnName("company_name");
                entity.Property(e => e.AvatarAssetId).HasColumnName("avatar_asset_id");
                entity.HasOne<MediaAsset>().WithMany().HasForeignKey(e => e.AvatarAssetId).OnDelete(DeleteBehavior.Restrict);
                // Preserve the stored, read-only avatar value without reinterpretation or conversion.
                entity.Property(e => e.AvatarUrl)
                    .HasColumnName("avatar_url")
                    .HasColumnType("text");
                entity.Property(e=>e.EmailVerifiedAt).HasColumnName("email_verified_at");
                entity.Property(e=>e.PhoneVerifiedAt).HasColumnName("phone_verified_at");
                entity.Property(e => e.Status).HasColumnName("status").HasConversion(
                    value => value == SmartParking.UserService.Domain.Enum.UserStatus.PendingVerification
                        ? "PENDING_VERIFICATION" : value == SmartParking.UserService.Domain.Enum.UserStatus.PendingApproval
                        ? "PENDING_APPROVAL" : value.ToString().ToUpperInvariant(),
                    value => Enum.Parse<SmartParking.UserService.Domain.Enum.UserStatus>(value.Replace("_", ""), true));
                entity.Property(e => e.FailedLoginAttempts).HasColumnName("failed_login_attempts");
                entity.Property(e => e.LockedUntil).HasColumnName("locked_until");
                entity.Property(e => e.AdminLockedAt).HasColumnName("admin_locked_at");
                entity.Property(e => e.AdminLockedReason).HasColumnName("admin_locked_reason").HasMaxLength(500);
                entity.Property(e => e.AdminDisabledAt).HasColumnName("admin_disabled_at");
                entity.Property(e => e.AdminDisabledReason).HasColumnName("admin_disabled_reason").HasMaxLength(500);
                
                entity.Property(e => e.CreatedOn).HasColumnName("created_at");
                entity.Property(e => e.ModifiedOn).HasColumnName("updated_at");
                entity.Property(e => e.DeletedOn).HasColumnName("deleted_at");

                entity.Ignore(e => e.IsDeleted);
                entity.Ignore(e => e.CreatedBy);
                entity.Ignore(e => e.ModifiedBy);
            });

            modelBuilder.Entity<Account>(entity =>
            {
                entity.ToTable("accounts");
                entity.HasKey(e => e.Id);
                entity.HasAlternateKey(e => new { e.Id, e.UserId }).HasName("AK_accounts_id_user_id");
                entity.Property(e => e.Id).HasColumnName("id");
                entity.Property(e => e.UserId).HasColumnName("user_id");
                entity.Property(e => e.TenantId).HasColumnName("tenant_id");
                entity.Property(e => e.RoleCode).HasColumnName("role_code").HasMaxLength(50).IsRequired();
                entity.HasIndex(e => e.RoleCode).HasDatabaseName("idx_accounts_role_code");
                entity.Property(e => e.SiteId).HasColumnName("site_id");
                entity.Property(e => e.Status).HasColumnName("status");
                entity.Property(e => e.AdminDisabledAt).HasColumnName("admin_disabled_at");
                entity.Property(e => e.AdminDisabledReason).HasColumnName("admin_disabled_reason").HasMaxLength(500);
                
                entity.Property(e => e.CreatedOn).HasColumnName("created_at");
                entity.Property(e => e.ModifiedOn).HasColumnName("updated_at");
                entity.Property(e => e.DeletedOn).HasColumnName("deleted_at");
                
                entity.Ignore(e => e.IsDeleted);
                entity.Ignore(e => e.CreatedBy);
                entity.Ignore(e => e.ModifiedBy);

                entity.HasOne(e => e.User)
                    .WithMany(u => u.Accounts)
                    .HasForeignKey(e => e.UserId);
                entity.HasOne(e => e.Role)
                    .WithMany(r => r.Accounts)
                    .HasForeignKey(e => e.RoleCode)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<UserAccessAuditEvent>(entity =>
            {
                entity.ToTable("user_access_audit_events");
                entity.HasKey(e => e.EventId);
                entity.Property(e => e.EventId).HasColumnName("event_id");
                entity.Property(e => e.ActorUserId).HasColumnName("actor_user_id");
                entity.Property(e => e.ActorRole).HasColumnName("actor_role").HasMaxLength(50).IsRequired();
                entity.Property(e => e.TargetUserId).HasColumnName("target_user_id");
                entity.Property(e => e.TargetAccountId).HasColumnName("target_account_id");
                entity.Property(e => e.Scope).HasColumnName("scope").HasMaxLength(20).IsRequired();
                entity.Property(e => e.Action).HasColumnName("action").HasMaxLength(30).IsRequired();
                entity.Property(e => e.PriorStateJson).HasColumnName("prior_state").HasColumnType("jsonb").IsRequired();
                entity.Property(e => e.ResultingStateJson).HasColumnName("resulting_state").HasColumnType("jsonb").IsRequired();
                entity.Property(e => e.Reason).HasColumnName("reason").HasMaxLength(500).IsRequired();
                entity.Property(e => e.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(128);
                entity.Property(e => e.RequestFingerprint).HasColumnName("request_fingerprint").HasMaxLength(128);
                entity.Property(e => e.CorrelationId).HasColumnName("correlation_id").HasMaxLength(128);
                entity.Property(e => e.RevokedSessionCount).HasColumnName("revoked_session_count");
                entity.Property(e => e.OccurredAt).HasColumnName("occurred_at");
                entity.HasIndex(e => new { e.ActorUserId, e.IdempotencyKey })
                    .IsUnique()
                    .HasFilter("idempotency_key IS NOT NULL")
                    .HasDatabaseName("uq_user_access_audit_idempotency");
            });

            modelBuilder.Entity<Role>(entity =>
            {
                entity.ToTable("roles");
                entity.HasKey(e => e.Code);
                entity.Property(e => e.Code).HasColumnName("code").HasMaxLength(50);
                entity.Property(e => e.Name).HasColumnName("name");
                entity.Property(e => e.Description).HasColumnName("description");
            });

            modelBuilder.Entity<AuthSession>(entity =>
            {
                entity.ToTable("user_refresh_tokens");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasColumnName("id");
                entity.Property(e => e.UserId).HasColumnName("user_id")
                    .Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Throw);
                entity.Property(e => e.AccountId).HasColumnName("account_id")
                    .Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Throw);
                entity.Property(e => e.AccessTokenId).HasColumnName("access_token_id");
                entity.Property(e => e.TokenHash).HasColumnName("token_hash").HasMaxLength(255);
                entity.Property(e => e.AccessExpiresAt).HasColumnName("access_expires_at");
                entity.Property(e => e.LastRefreshedAt).HasColumnName("last_refreshed_at").HasDefaultValueSql("CURRENT_TIMESTAMP");
                entity.Property(e => e.ExpiresAt).HasColumnName("expires_at");
                entity.Property(e => e.IsRevoked).HasColumnName("is_revoked");
                entity.Property(e => e.CreatedAt).HasColumnName("created_at");
                entity.HasIndex(e => e.TokenHash).IsUnique();
                entity.HasIndex(e => e.AccessTokenId).IsUnique();
                entity.HasIndex(e => new { e.AccountId, e.UserId });
                entity.HasOne<Account>().WithMany().HasForeignKey(e => new { e.AccountId, e.UserId })
                    .HasPrincipalKey(a => new { a.Id, a.UserId }).OnDelete(DeleteBehavior.Restrict)
                    .HasConstraintName("FK_user_refresh_tokens_accounts_account_id_user_id");
                entity.HasOne<User>().WithMany().HasForeignKey(e => e.UserId);
            });
        }
        private static void MapWorkflow<T>(ModelBuilder builder, string table, string key) where T : class
        {
            var entity = builder.Entity<T>();
            entity.ToTable(table); entity.HasKey(key);
            foreach (var property in typeof(T).GetProperties())
                entity.Property(property.Name).HasColumnName(System.Text.RegularExpressions.Regex.Replace(property.Name, "([a-z0-9])([A-Z])", "$1_$2").ToLowerInvariant());
            entity.HasOne<User>().WithMany().HasForeignKey("UserId").OnDelete(DeleteBehavior.Restrict);
        }
    }
}
