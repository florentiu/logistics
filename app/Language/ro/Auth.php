<?php

/**
 * Textele CodeIgniter Shield în română (doar cele folosite în TMS; restul vin în engleză).
 */
return [
    'invalidUser'       => 'Nu găsesc utilizatorul.',
    'bannedUser'        => 'Contul tău e blocat. Vorbește cu un administrator.',
    'logOutBannedUser'  => 'Ai fost deconectat: contul tău a fost blocat.',
    'badAttempt'        => 'Nu te-am putut autentifica. Verifică emailul și parola.',
    'invalidPassword'   => 'Nu te-am putut autentifica. Verifică emailul și parola.', // la fel ca badAttempt: nu spunem dacă emailul există
    'throttled'         => 'Prea multe încercări de pe această adresă. Încearcă din nou peste {0} secunde.',
    'notEnoughPrivilege' => 'Nu ai drepturi pentru această acțiune.',

    'email'           => 'Email',
    'username'        => 'Nume de utilizator',
    'password'        => 'Parolă',
    'passwordConfirm' => 'Parola (din nou)',

    'register'         => 'Cont nou',
    'registerDisabled' => 'Conturile noi le face un administrator.',
    'login'            => 'Autentificare',
    'rememberMe'       => 'Ține-mă minte',
    'magicLinkDisabled' => 'Autentificarea prin link pe email nu e activă.',
    'successLogout'    => 'Te-ai deconectat.',
    'backToLogin'      => 'Înapoi la autentificare',

    'errorPasswordLength'       => 'Parola trebuie să aibă cel puțin {0, number} caractere.',
    'suggestPasswordLength'     => 'O frază de câteva cuvinte e o parolă sigură și ușor de ținut minte.',
    'errorPasswordCommon'       => 'Parola e prea des folosită.',
    'suggestPasswordCommon'     => 'Parola a fost comparată cu peste 65.000 de parole des folosite sau scurse.',
    'errorPasswordPersonal'     => 'Parola nu poate conține date personale (nume, email).',
    'suggestPasswordPersonal'   => 'Nu folosi variante ale emailului sau numelui de utilizator.',
    'errorPasswordTooSimilar'   => 'Parola seamănă prea mult cu numele de utilizator.',
    'suggestPasswordTooSimilar' => 'Nu folosi bucăți din numele de utilizator în parolă.',
    'errorPasswordPwned'        => 'Parola {0} a apărut într-o scurgere de date de {1, number} ori, în {2} baze compromise.',
    'suggestPasswordPwned'      => '{0} nu trebuie folosită ca parolă. Dacă o folosești undeva, schimb-o.',
    'errorPasswordEmpty'        => 'Completează parola.',
    'errorPasswordTooLongBytes' => 'Parola nu poate avea mai mult de {param} octeți.',
    'passwordChangeSuccess'     => 'Parola a fost schimbată.',
    'userDoesNotExist'          => 'Parola nu a fost schimbată: utilizatorul nu există.',

    'unknownGroup'      => '{0} nu e un grup valid.',
    'unknownPermission' => '{0} nu e o permisiune validă.',
];
