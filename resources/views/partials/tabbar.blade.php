@php
  /**
   * Sub bara de sus: paginile secțiunii curente, ca taburi, sau, pe o pagină din afara
   * secțiunilor (panoul principal), titlul ei. Titlul paginii e mereu <h1>; lângă
   * taburi e ascuns, pentru că îl arată deja tabul activ.
   *
   * @var \App\Navigation\Navigation $navigation
   */
  $path    = request()->path();
  $section = $navigation->sectionOf($path);
  $current = $navigation->pageAt($path);
@endphp
<div class="tabbar" id="tabbar">
  @if ($section)
    <h1 class="visually-hidden">{{ $title ?? $current?->label }}</h1>
    <nav class="tabs" aria-label="Paginile din {{ $section->area->title() }}">
      @foreach ($section->pages as $page)
        <a href="{{ url($page->url) }}" class="tab" data-label="{{ $page->label }}" aria-current="{{ $current?->url === $page->url ? 'page' : 'false' }}"@if ($page->key) title="{{ $page->label }} · {{ $page->shortcut() }}"@endif>{{ $page->label }}</a>
      @endforeach
    </nav>
  @else
    <h1 class="tabbar-title">{{ $title ?? '' }}</h1>
  @endif
</div>
