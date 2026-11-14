<?php

namespace App\Controllers\Api;

use App\Controllers\BaseController;
use CodeIgniter\HTTP\ResponseInterface;
use Config\Database;

/**
 * POST /api/demo/reset — regenerează datele demo: flota, comenzile din ultimele
 * 7 zile (până acum) și planurile zilelor trecute; șterge mutările și setările.
 */
class Demo extends BaseController
{
    public function reset(): ResponseInterface
    {
        Database::seeder()->call('DemoSeeder');

        return $this->response->setJSON(['ok' => true]);
    }
}
