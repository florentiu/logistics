<?php

/** Mesajele de validare folosite în TMS (restul vin în engleză). */
return [
    'required' => 'Completează câmpul :attribute.',
    'string'   => 'Câmpul :attribute trebuie să fie text.',
    'email'    => 'Câmpul :attribute trebuie să fie o adresă de email validă.',
    'max'      => ['string' => 'Câmpul :attribute poate avea cel mult :max caractere.'],
    'min'      => ['string' => 'Câmpul :attribute trebuie să aibă cel puțin :min caractere.'],
    'unique'   => 'Valoarea din câmpul :attribute e deja folosită.',

    'attributes' => [
        'email'    => 'email',
        'password' => 'parolă',
        'name'     => 'nume',
    ],
];
