<!doctype html>
<html lang="ro">
<head>
  <meta charset="utf-8">
  <meta name="viewport" content="width=device-width, initial-scale=1">
  <title>@yield('title') · TMS</title>
  @vite('src/main.js')
  @if (function_exists('tenant') && tenant())
    {!! app(\App\Appearance\Appearance::class)->style() !!}
  @endif
</head>
<body>
  <main class="auth-page">
    <div class="auth-card">
      <div class="card-body p-4">
        <div class="caps mb-2">Eroare @yield('code')</div>
        <h1 class="h5 mb-2">@yield('title')</h1>
        <p class="text-body-secondary mb-4">@yield('message')</p>
        <a class="btn btn-primary" href="{{ url('/') }}">Înapoi la panou</a>
      </div>
    </div>
  </main>
</body>
</html>
