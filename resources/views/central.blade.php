<!doctype html>
<html lang="ro">
<head>
  <meta charset="utf-8">
  <meta name="viewport" content="width=device-width, initial-scale=1">
  <title>{{ $title }}</title>
  @vite('src/main.js')
</head>
<body>
  <main class="auth-page">
    <div class="auth-card">
      <div class="card-body p-4">
        <div class="auth-brand"><span class="sidebar-mark">TMS</span>Platforma TMS</div>
        <p class="mb-2">Fiecare firmă are adresa ei: <span class="mono">firma.{{ request()->getHost() }}</span>.</p>
        <p class="text-body-secondary small mb-0">O firmă nouă: <span class="mono">php artisan tms:firma &lt;id&gt; "&lt;nume&gt;"</span></p>
      </div>
    </div>
  </main>
</body>
</html>
