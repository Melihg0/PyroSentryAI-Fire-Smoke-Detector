using CommunityToolkit.Mvvm.Messaging;
using LibVLCSharp.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using PyroSentryAI.Models; // DbContext'imiz bu namespace içinde
using PyroSentryAI.Services.Configuration;
using PyroSentryAI.Services.Implementations;
using PyroSentryAI.Services.Interfaces;
using PyroSentryAI.ViewModels;
using PyroSentryAI.Views;
using System;
using System.Windows;
using System.Windows.Threading;

namespace PyroSentryAI
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        public static IHost? AppHost { get; private set; }
        public App()
        {
            Core.Initialize();
            this.DispatcherUnhandledException += OnDispatcherUnhandledException;

            AppHost = Host.CreateDefaultBuilder().ConfigureServices((context, services) =>
            {
                string connectionString = context.Configuration.GetConnectionString("DefaultConnection");
                var appSettings = context.Configuration.GetSection("AppSettings").Get<AppSettings>();

                // Validate configuration at startup to fail fast with clear error messages
                ConfigurationValidator.ValidateStartupConfiguration(connectionString, appSettings);

                services.Configure<AppSettings>(context.Configuration.GetSection("AppSettings"));
                services.AddDbContextFactory<PyroSentryAiDbContext>(options =>
                {
                    options.UseSqlServer(connectionString, sql =>
                    {
                        sql.EnableRetryOnFailure();
                    });
                });

                var vlcOptions = new string[] { "--no-osd", "--no-snapshot-preview" };
                services.AddSingleton(new LibVLC(vlcOptions));

                services.AddScoped<IAuthenticationService, AuthenticationService>();
                services.AddSingleton<IAIAnalysisService, AIAnalysisService>();
                services.AddScoped<IDatabaseService, DatabaseService>();
                services.AddSingleton<ICameraViewModelFactory, CameraViewModelFactory>();

                services.AddTransient<LoginViewModel>();
                services.AddTransient<MainViewModel>();
                services.AddTransient<HomeViewModel>();
                services.AddTransient<LogsViewModel>();
                services.AddTransient<SettingsViewModel>();

                services.AddTransient<LoginView>();
                services.AddTransient<MainView>();

                services.AddSingleton<IMessenger>(WeakReferenceMessenger.Default);
                services.AddSingleton<IServiceProvider>(sp => sp);
            })
                .Build();
        }

        protected override async void OnStartup(StartupEventArgs e)
        {
            await AppHost!.StartAsync();
            var startupForm = AppHost.Services.GetRequiredService<LoginView>();
            startupForm.Show();
            base.OnStartup(e);
        }

        private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            MessageBox.Show($"Beklenmeyen bir hata oluştu: {e.Exception.Message}", "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
            e.Handled = true;
        }

        protected override void OnExit(ExitEventArgs e)
        {
            if (AppHost != null)
            {
                AppHost.StopAsync().GetAwaiter().GetResult();
                if (AppHost is IAsyncDisposable asyncDisposable)
                {
                    asyncDisposable.DisposeAsync().AsTask().GetAwaiter().GetResult();
                }
                else
                {
                    AppHost.Dispose();
                }
            }

            base.OnExit(e);
        }
    }
}
