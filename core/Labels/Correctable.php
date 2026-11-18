<?php

namespace Tms\Labels;

/**
 * Un bloc al foii (readonly) care se poate corecta de mână: withValue() dă același
 * bloc, cu o singură valoare schimbată. Proprietatea trebuie să fie un parametru al
 * constructorului (altfel PHP aruncă eroare, nu trece mai departe în tăcere).
 */
trait Correctable
{
    public function withValue(string $property, mixed $value): static
    {
        return new static(...[$property => $value] + get_object_vars($this));
    }
}
