<!doctype html>
@php $appearance = app(\App\Appearance\Appearance::class); @endphp
<html lang="ro" data-scheme="{{ $appearance->scheme() }}">
<head>
  <meta charset="utf-8">
  <meta name="viewport" content="width=device-width, initial-scale=1">
  <meta name="base-url" content="{{ url('/') }}">
  <title>Autentificare · TMS</title>
  @vite('src/main.js')
  {!! $appearance->style() !!}
</head>
<body>
  <main class="auth-page">
    <div class="auth-card">
      <div class="card-body p-4">
        @php $company = app(\Tms\Planning\PlanService::class)->settings()['company']; @endphp
        <div class="auth-brand">
          @if (($company['logoFile'] ?? '') !== '')
            <img src="{{ url('logo-firma?v=' . $company['logoVersion']) }}" alt="{{ $company['name'] ?: 'Logo' }}">
          @else
            <span class="sidebar-mark">TMS</span>{{ $company['name'] ?? '' }}
          @endif
        </div>
        <h1 class="h5 mb-1">Autentificare</h1>
        <p class="text-body-secondary small mb-4">Intră cu emailul și parola contului tău.</p>

        @if ($errors->any())
          <div class="alert alert-danger small" role="alert">
            @foreach ($errors->all() as $error)
              <div>{{ $error }}</div>
            @endforeach
          </div>
        @endif
        @if (session('status'))
          <div class="alert alert-success small" role="alert">{{ session('status') }}</div>
        @endif

        <form action="{{ route('login') }}" method="post">
          @csrf

          <div class="mb-3">
            <label class="form-label" for="email">Email</label>
            <input type="email" class="form-control" id="email" name="email" inputmode="email" autocomplete="email" value="{{ old('email') ?? '' }}" required autofocus>
          </div>

          <div class="mb-3">
            <label class="form-label" for="password">Parolă</label>
            <input type="password" class="form-control" id="password" name="password" autocomplete="current-password" required>
          </div>

          <div class="form-check mb-3">
            <input type="checkbox" class="form-check-input" id="remember" name="remember" @checked(old('remember'))>
            <label class="form-check-label" for="remember">Ține-mă minte</label>
          </div>

          <button type="submit" class="btn btn-primary w-100">Intră în cont</button>
        </form>

        <p class="text-body-secondary small mt-4 mb-0">Nu ai cont? Ți-l face un administrator.</p>
      </div>
    </div>
  </main>
</body>
</html>
