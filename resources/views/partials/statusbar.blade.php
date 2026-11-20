{{--
  Bara de status: jos, pe toată lățimea ferestrei, mereu vizibilă (conținutul se
  derulează deasupra ei). Stânga: etapa zilei, planul, rutarea și legătura cu
  serverul, puse de modulele pornite (data-providers → src/status/<nume>.js). Dreapta:
  firma (din Setări, prin AppServiceProvider) și versiunea.
--}}
<footer class="statusbar" id="statusbar" aria-label="Starea aplicației" data-providers="{{ implode(' ', $statusProviders) }}">
  <div class="statusbar-left" data-ref="live" aria-live="polite">
    @if ($statusProviders)
      <span class="statusbar-item"><span class="statusbar-dot" aria-hidden="true"></span><span>Se încarcă…</span></span>
    @endif
  </div>
  <div class="statusbar-right">
    @if ($company->name !== '')<span class="statusbar-item">{{ $company->name }}</span>@endif
    <span class="statusbar-item">TMS {{ config('app.version') }}</span>
  </div>
</footer>
