@php
/**
 * Meniul din stânga.
 * Pentru o pagină nouă: adaugi ruta în routes/tenant.php și un rând aici.
 * Linkul activ se marchează automat după URL-ul curent.
 */
$menu = [
    '' => [
        ['url' => '/', 'label' => 'Panou principal', 'icon' => '<rect x="3" y="3" width="7" height="9" rx="1.5"/><rect x="14" y="3" width="7" height="5" rx="1.5"/><rect x="14" y="12" width="7" height="9" rx="1.5"/><rect x="3" y="16" width="7" height="5" rx="1.5"/>'],
    ],
    'Operațiuni' => [
        ['url' => 'orders', 'label' => 'Comenzi', 'icon' => '<rect x="5" y="4" width="14" height="17" rx="2"/><rect x="9" y="2" width="6" height="4" rx="1"/><path d="M9 11h6M9 15h4"/>'],
        ['url' => 'planning', 'label' => 'Planificare', 'icon' => '<rect x="3" y="5" width="18" height="16" rx="2"/><path d="M3 10h18M8 3v4M16 3v4"/>'],
        ['url' => 'trips', 'label' => 'Curse', 'icon' => '<circle cx="6" cy="19" r="2.5"/><circle cx="18" cy="5" r="2.5"/><path d="M8.5 19H17a3.5 3.5 0 0 0 0-7H7a3.5 3.5 0 0 1 0-7h8.5"/>'],
        ['url' => 'labels', 'label' => 'Foi colete', 'icon' => '<path d="M3 12V4a1 1 0 0 1 1-1h8l9 9-9 9z"/><circle cx="7.5" cy="7.5" r="1.5"/>'],
        ['url' => 'history', 'label' => 'Istoric', 'icon' => '<circle cx="12" cy="12" r="9"/><path d="M12 7v5l3 2"/>'],
    ],
    'Flotă' => [
        ['url' => 'vehicles', 'label' => 'Vehicule', 'icon' => '<path d="M2 5h12v11H2zM14 9h4l4 4v3h-8"/><circle cx="6" cy="18" r="2"/><circle cx="18" cy="18" r="2"/>'],
    ],
    'Administrare' => [
        ['url' => 'settings', 'label' => 'Setări', 'icon' => '<path d="M4 6h9M17 6h3M4 12h3M11 12h9M4 18h11M19 18h1"/><circle cx="15" cy="6" r="2"/><circle cx="9" cy="12" r="2"/><circle cx="17" cy="18" r="2"/>'],
        ['url' => 'appearance', 'label' => 'Aspect', 'icon' => '<path d="M3 3h8v8H3zM13 3h8v8h-8zM3 13h8v8H3z"/><path d="M13 17h8M17 13v8"/>'],
    ],
];
@endphp
{{-- Firma (din Setări, prin AppServiceProvider): logo-ul, dacă e încărcat, altfel numele --}}
<aside class="sidebar" id="sidebar">
  <a href="{{ url('/') }}" class="sidebar-brand" title="Panou principal">
    @if ($company->hasLogo())
      <span class="sidebar-logo"><img src="{{ url('company-logo?v=' . $company->logoVersion) }}" alt="{{ $company->name ?: 'Logo' }}"></span>
    @else
      <span class="sidebar-mark">TMS</span>
      @if ($company->name !== '')<span class="sidebar-name">{{ $company->name }}</span>@endif
    @endif
  </a>

  <nav class="sidebar-nav" aria-label="Meniu principal">
    @foreach ($menu as $group => $items)
      @if ($group !== '')
        <div class="sidebar-group">{{ $group }}</div>
      @endif

      @foreach ($items as $item)
        @php $active = $item['url'] === '/' ? request()->is('/') : request()->is($item['url'], $item['url'] . '/*'); @endphp
        <a href="{{ url($item['url']) }}" @if ($active) class="active" aria-current="page" @endif>
          <svg class="icon" viewBox="0 0 24 24">{!! $item['icon'] !!}</svg>
          {{ $item['label'] }}
        </a>
      @endforeach
    @endforeach
  </nav>

  <div class="sidebar-footer">v0.1</div>
</aside>
