<?php

namespace Tms\Shipping;

use DomainException;

/** O schimbare pe care starea expedierii nu o permite (sau un AWB care nu e bun); mesajul e pentru oameni. */
final class InvalidTransition extends DomainException
{
}
