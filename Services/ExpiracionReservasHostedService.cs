namespace TechStoreMVC.Services
{
    /// <summary>
    /// Devuelve al inventario el stock de las ventas pendientes cuya reserva
    /// venció. Sin este servicio, un cliente que abandona la pasarela dejaría
    /// producto bloqueado indefinidamente.
    ///
    /// Es seguro con varias réplicas en Docker Swarm: la liberación real ocurre
    /// dentro de un UPDATE condicional, de modo que si dos réplicas procesan la
    /// misma venta a la vez, solo una devuelve las unidades.
    /// </summary>
    public class ExpiracionReservasHostedService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<ExpiracionReservasHostedService> _logger;
        private static readonly TimeSpan Intervalo = TimeSpan.FromMinutes(2);

        public ExpiracionReservasHostedService(
            IServiceScopeFactory scopeFactory,
            ILogger<ExpiracionReservasHostedService> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // Margen inicial: deja que las migraciones y el seeder terminen.
            try { await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken); }
            catch (OperationCanceledException) { return; }

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var checkout = scope.ServiceProvider.GetRequiredService<ICheckoutService>();
                    var expiradas = await checkout.ExpirarReservasVencidasAsync(stoppingToken);

                    if (expiradas > 0)
                        _logger.LogInformation(
                            "Reservas expiradas y stock devuelto: {Cantidad}", expiradas);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Fallo el ciclo de expiracion de reservas");
                }

                try { await Task.Delay(Intervalo, stoppingToken); }
                catch (OperationCanceledException) { break; }
            }
        }
    }
}
