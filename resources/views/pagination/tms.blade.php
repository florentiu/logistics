{{-- Paginarea (Bootstrap + tema TMS), cu 2 pagini în jurul celei curente --}}
@if ($paginator->hasPages())
<nav aria-label="Paginare">
  <ul class="pagination pagination-sm mb-0">
    @if ($paginator->onFirstPage())
      <li class="page-item disabled"><span class="page-link">«</span></li>
      <li class="page-item disabled"><span class="page-link">‹</span></li>
    @else
      <li class="page-item"><a class="page-link" href="{{ $paginator->url(1) }}" aria-label="Prima pagină">«</a></li>
      <li class="page-item"><a class="page-link" href="{{ $paginator->previousPageUrl() }}" aria-label="Pagina anterioară">‹</a></li>
    @endif

    @foreach ($elements as $element)
      @if (is_string($element))
        <li class="page-item disabled"><span class="page-link">{{ $element }}</span></li>
      @elseif (is_array($element))
        @foreach ($element as $page => $url)
          <li class="page-item @if ($page == $paginator->currentPage()) active @endif" @if ($page == $paginator->currentPage()) aria-current="page" @endif>
            <a class="page-link" href="{{ $url }}">{{ $page }}</a>
          </li>
        @endforeach
      @endif
    @endforeach

    @if ($paginator->hasMorePages())
      <li class="page-item"><a class="page-link" href="{{ $paginator->nextPageUrl() }}" aria-label="Pagina următoare">›</a></li>
      <li class="page-item"><a class="page-link" href="{{ $paginator->url($paginator->lastPage()) }}" aria-label="Ultima pagină">»</a></li>
    @else
      <li class="page-item disabled"><span class="page-link">›</span></li>
      <li class="page-item disabled"><span class="page-link">»</span></li>
    @endif
  </ul>
</nav>
@endif
