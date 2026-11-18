<?php

namespace App\Filters;

use CodeIgniter\Filters\FilterInterface;
use CodeIgniter\HTTP\RequestInterface;
use CodeIgniter\HTTP\ResponseInterface;
use Config\Database;

/**
 * La prima pornire (fără flotă sau fără comenzi) punem datele demo,
 * ca aplicația să aibă ce arăta. Rulează înaintea fiecărei cereri.
 */
class DemoData implements FilterInterface
{
    public function before(RequestInterface $request, $arguments = null)
    {
        $db = Database::connect();
        if ($db->table('vehicles')->countAllResults() === 0 || $db->table('orders')->countAllResults() === 0) {
            Database::seeder()->call('DemoSeeder');
        }

        return null;
    }

    public function after(RequestInterface $request, ResponseInterface $response, $arguments = null)
    {
        return null;
    }
}
