using MassTransit;

namespace UserService.Persistence;

public static class ProfileOutboxRegistration
{
    public static void AddProfileOutbox(this IBusRegistrationConfigurator registration)
    {
        registration.AddEntityFrameworkOutbox<AppDbContext>(outbox =>
        {
            outbox.UsePostgres();
            outbox.QueryDelay = TimeSpan.FromSeconds(1);
            outbox.UseBusOutbox();
        });
    }
}
