@php
  /**
   * Bara de sus: panoul cu toate paginile, sigla (pagina principală), secțiunile
   * (App\Navigation\Navigation), căutarea (Ctrl K, src/palette.js) și contul, cu
   * Administrarea. Secțiunea curentă se marchează după adresă. Scurtăturile (G apoi
   * litera, src/shell.js) se citesc din linkurile panoului (data-key).
   *
   * @var \App\Navigation\Navigation $navigation
   * @var \Tms\Settings\Company      $company
   */
  $path    = request()->path();
  $section = $navigation->sectionOf($path);
  $current = $navigation->pageAt($path);
  $user    = auth()->user();
  $homeKey = \App\Modules\MenuItem::HOME_KEY;
  $home    = 'G ' . strtoupper($homeKey);
@endphp
<header class="shell" id="shell">
  <button type="button" class="shell-btn" data-shell-toggle="switcher" aria-controls="switcher" aria-expanded="false" title="Toate paginile">
    <svg class="icon" viewBox="0 0 24 24" aria-hidden="true"><path d="M4 4h6v6H4zM14 4h6v6h-6zM4 14h6v6H4zM14 14h6v6h-6z"/></svg>
    <span class="visually-hidden">Toate paginile</span>
  </button>

  {{-- Firma (din Setări): logo-ul, dacă e încărcat, altfel semnul și numele --}}
  <a href="{{ url('/') }}" class="shell-brand" aria-label="Panou principal{{ $company->name !== '' ? ' · ' . $company->name : '' }}" title="Panou principal · {{ $home }}">
    @if ($company->hasLogo())
      <span class="shell-logo"><img src="{{ url('company-logo?v=' . $company->logoVersion) }}" alt=""></span>
    @else
      <span class="brand-mark" aria-hidden="true">TMS</span>
      @if ($company->name !== '')
        <span class="shell-company" aria-hidden="true">{{ $company->name }}</span>
      @endif
    @endif
  </a>

  <nav class="shell-sections" aria-label="Secțiunile aplicației">
    @foreach ($navigation->bar() as $item)
      <a href="{{ url($item->first()->url) }}" class="shell-section" aria-current="{{ $section?->area === $item->area ? 'true' : 'false' }}">{{ $item->area->title() }}</a>
    @endforeach
  </nav>

  {{-- Pe ecrane înguste, secțiunile stau în panou: butonul arată unde ești --}}
  <button type="button" class="shell-picker" data-shell-toggle="switcher" aria-controls="switcher" aria-expanded="false">
    <span>{{ $section?->area->title() ?? ($title ?? 'Panou principal') }}</span>
    <svg class="icon" viewBox="0 0 24 24" aria-hidden="true"><path d="m6 9 6 6 6-6"/></svg>
  </button>

  <button type="button" class="shell-search" data-palette aria-label="Caută o pagină sau un cod" aria-keyshortcuts="Control+K Meta+K /">
    <svg class="icon" viewBox="0 0 24 24" aria-hidden="true"><circle cx="11" cy="11" r="6.5"/><path d="m16 16 4.5 4.5"/></svg>
    <span class="shell-search-text">Caută o pagină sau un cod</span>
    <kbd class="kbd" data-ref="palette-key">Ctrl K</kbd>
  </button>

  {{-- Ce e de rezolvat acum, din toate modulele (src/attention.js, GET api/attention) --}}
  <div class="dropdown" data-attention>
    <button type="button" class="shell-btn shell-attention" data-bs-toggle="dropdown" aria-expanded="false" aria-label="De rezolvat" title="De rezolvat">
      <svg class="icon" viewBox="0 0 24 24" aria-hidden="true"><path d="M12 4 2.8 20h18.4z"/><path d="M12 10v4.5M12 17v.6"/></svg>
      <span class="attention-count" data-ref="attention-count" hidden></span>
    </button>
    <div class="dropdown-menu dropdown-menu-end attention-menu">
      <div class="attention-menu-head"><strong>De rezolvat</strong><span data-ref="attention-summary"></span></div>
      <div data-ref="attention-list"><p class="attention-empty">Se încarcă…</p></div>
    </div>
  </div>

  <div class="dropdown">
    <button type="button" class="shell-user" data-bs-toggle="dropdown" aria-expanded="false" aria-label="Contul meu">
      <span class="avatar" aria-hidden="true">{{ $user?->initials() }}</span>
      <span class="shell-user-text"><strong>{{ $user?->displayName() }}</strong><span>{{ $user?->roleTitle() }}</span></span>
      <svg class="icon shell-chevron" viewBox="0 0 24 24" aria-hidden="true"><path d="m6 9 6 6 6-6"/></svg>
    </button>
    <div class="dropdown-menu dropdown-menu-end account-menu">
      <div class="account-who">
        <strong>{{ $user?->displayName() }}</strong>
        <span>{{ $user?->email }} · {{ $user?->roleTitle() }}</span>
      </div>
      @foreach ($navigation->account() as $item)
        <div class="dropdown-divider"></div>
        <h2 class="dropdown-header">{{ $item->area->title() }}</h2>
        @foreach ($item->pages as $page)
          <a href="{{ url($page->url) }}" @class(['dropdown-item', 'is-current' => $current?->url === $page->url]) aria-current="{{ $current?->url === $page->url ? 'page' : 'false' }}">
            <svg class="icon" viewBox="0 0 24 24" aria-hidden="true">{!! $page->icon !!}</svg>
            {{ $page->label }}
          </a>
        @endforeach
      @endforeach
      <div class="dropdown-divider"></div>
      <form method="post" action="{{ route('logout') }}" class="m-0">
        @csrf
        <button type="submit" class="dropdown-item">Ieșire</button>
      </form>
    </div>
  </div>

  {{-- Toate paginile, pe secțiuni: se deschide din butonul din stânga (sau din cel cu secțiunea, pe telefon) --}}
  <div class="shell-switcher" id="switcher" hidden>
    @if ($navigation->hasHome())
      <section class="switcher-group">
        <h2>Acasă</h2>
        <p>Ce e de urmărit azi</p>
        <a href="{{ url('/') }}" data-page="Panou principal" data-key="{{ $homeKey }}" aria-current="{{ trim($path, '/') === '' ? 'page' : 'false' }}">
          <svg class="icon" viewBox="0 0 24 24" aria-hidden="true"><rect x="3" y="3" width="7" height="9"/><rect x="14" y="3" width="7" height="5"/><rect x="14" y="12" width="7" height="9"/><rect x="3" y="16" width="7" height="5"/></svg>
          <span>Panou principal</span>
          <kbd class="kbd">{{ $home }}</kbd>
        </a>
      </section>
    @endif
    @foreach ($navigation->sections() as $item)
      <section class="switcher-group">
        <h2>{{ $item->area->title() }}</h2>
        <p>{{ $item->area->description() }}</p>
        @foreach ($item->pages as $page)
          <a href="{{ url($page->url) }}" data-page="{{ $page->label }}" data-section="{{ $item->area->title() }}"@if ($page->key) data-key="{{ $page->key }}"@endif aria-current="{{ $current?->url === $page->url ? 'page' : 'false' }}">
            <svg class="icon" viewBox="0 0 24 24" aria-hidden="true">{!! $page->icon !!}</svg>
            <span>{{ $page->label }}</span>
            @if ($page->key)
              <kbd class="kbd">{{ $page->shortcut() }}</kbd>
            @endif
          </a>
        @endforeach
      </section>
    @endforeach
  </div>
</header>
