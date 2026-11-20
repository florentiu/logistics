@php $appearance = app(\App\Appearance\Appearance::class); @endphp
<!doctype html>
<html lang="ro" data-scheme="{{ $appearance->scheme() }}">
<head>
  <meta charset="utf-8">
  <meta name="viewport" content="width=device-width, initial-scale=1">
  <meta name="base-url" content="{{ url('/') }}">
  <meta name="modules" content="{{ implode(' ', array_map(static fn ($m) => $m->id(), app(\App\Modules\Modules::class)->enabled())) }}">
  <meta name="csrf-token" content="{{ csrf_token() }}">
  <title>{{ $title ?? 'Admin' }} · TMS</title>
  @vite('src/main.js')
  {!! $appearance->style() !!}
</head>
<body>
  {{-- Fereastra: bara de sus (zonele), taburile zonei, pagina și bara de status.
       La navigarea fără reîncărcare, src/navigator.js înlocuiește #shell, #tabbar și #content. --}}
  <div class="app">
    @include('partials.shell')
    @include('partials.tabbar')

    <main class="content" id="content" tabindex="-1">
      @yield('content')
    </main>

    @include('partials.statusbar')
  </div>
</body>
</html>
