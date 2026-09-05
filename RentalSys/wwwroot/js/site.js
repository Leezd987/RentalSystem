// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// Write your JavaScript code.

document.addEventListener('click', function (e) {
    const toggle = e.target.closest('[data-password-toggle]');
    if (!toggle) return;

    const input = document.getElementById(toggle.getAttribute('data-password-toggle'));
    if (!input) return;

    const isHidden = input.type === 'password';
    input.type = isHidden ? 'text' : 'password';

    const icon = toggle.querySelector('i');
    if (icon) icon.className = isHidden ? 'bi bi-eye-slash' : 'bi bi-eye';
});
