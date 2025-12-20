using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Controls;
using PyroSentryAI.Services.Interfaces;

namespace PyroSentryAI.ViewModels
{
    /// <summary>
    /// ViewModel for the login screen.
    /// Handles user authentication with input validation and error messaging.
    /// </summary>
    public partial class LoginViewModel: ObservableObject
    {
        private readonly IAuthenticationService _authService;
        private string _password;

        /// <summary>
        /// Triggered when login succeeds, allowing the view to show the main window.
        /// </summary>
        public event Action LoginSuccess;

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(LoginasyncCommand))]
        private bool _isLoggingIn;

        /// <summary>
        /// Inverse of IsLoggingIn for button enabled state binding.
        /// </summary>
        public bool IsNotLoggingIn => !_isLoggingIn;


        [ObservableProperty]
        private string _username;

        [ObservableProperty]
        private string _errorMessage;

        [ObservableProperty]
        private bool _hasError;


        public LoginViewModel(IAuthenticationService authService)
        {
            _authService = authService;
        }

        /// <summary>
        /// Called by the view when password changes (passwords shouldn't be bound directly).
        /// </summary>
        public void SetPassword(string password)
        {
            _password = password;
        }

        /// <summary>
        /// Girdileri kontrol eder ve geçerliyse giriş denemesi yapar.
        /// </summary>
        [RelayCommand(CanExecute = nameof(IsNotLoggingIn))]
        private async Task Loginasync()     
        {
            IsLoggingIn = true;
            try
            {
                HasError = false;
                ErrorMessage = "";

                if (!ValidateInput())
                {
                    return;    // Doğrulama başarısızsa işlemi sonlandır.
                }

                bool isValid = await _authService.AuthenticateAsync(Username, _password);
                if (isValid)
                {
                    // Trigger event to allow view to show main window
                    LoginSuccess?.Invoke();
                }
                else
                {
                    HasError = true;
                    ErrorMessage = "Kullanıcı adı veya şifre hatalı.";
                }
            }
            catch (Exception ex)
            {
                HasError = true;
                ErrorMessage = $"Beklenmedik bir hata oluştu: {ex.Message}";
            }
            finally
            {
                IsLoggingIn = false; 
            }
        }

        /// <summary>
        /// Validates input fields before attempting authentication.
        /// Sets error message and returns false if validation fails.
        /// </summary>
        private bool ValidateInput()
        {
            if (string.IsNullOrWhiteSpace(Username))
            {
                HasError = true;
                ErrorMessage = "Lütfen kullanıcı adınızı girin.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(_password))
            {
                HasError = true;
                ErrorMessage = "Lütfen şifrenizi girin.";
                return false;
            }

            if (_password.Length < 6)
            {
                HasError = true;
                ErrorMessage = "Şifre en az 6 karakter olmalıdır.";
                return false;
            }

            return true;
        }
    }
}
