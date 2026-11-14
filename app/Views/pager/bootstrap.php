<?php

/**
 * Paginare cu stilul Bootstrap.
 *
 * @var CodeIgniter\Pager\PagerRenderer $pager
 */
$pager->setSurroundCount(2);
?>
<nav aria-label="Paginare">
  <ul class="pagination pagination-sm mb-0">
    <?php if ($pager->hasPreviousPage()) : ?>
      <li class="page-item"><a class="page-link" href="<?= $pager->getFirst() ?>" aria-label="Prima pagină">«</a></li>
      <li class="page-item"><a class="page-link" href="<?= $pager->getPreviousPage() ?>" aria-label="Pagina anterioară">‹</a></li>
    <?php else : ?>
      <li class="page-item disabled"><span class="page-link">«</span></li>
      <li class="page-item disabled"><span class="page-link">‹</span></li>
    <?php endif ?>

    <?php foreach ($pager->links() as $link) : ?>
      <li class="page-item<?= $link['active'] ? ' active' : '' ?>"<?= $link['active'] ? ' aria-current="page"' : '' ?>>
        <a class="page-link" href="<?= $link['uri'] ?>"><?= $link['title'] ?></a>
      </li>
    <?php endforeach ?>

    <?php if ($pager->hasNextPage()) : ?>
      <li class="page-item"><a class="page-link" href="<?= $pager->getNextPage() ?>" aria-label="Pagina următoare">›</a></li>
      <li class="page-item"><a class="page-link" href="<?= $pager->getLast() ?>" aria-label="Ultima pagină">»</a></li>
    <?php else : ?>
      <li class="page-item disabled"><span class="page-link">›</span></li>
      <li class="page-item disabled"><span class="page-link">»</span></li>
    <?php endif ?>
  </ul>
</nav>
