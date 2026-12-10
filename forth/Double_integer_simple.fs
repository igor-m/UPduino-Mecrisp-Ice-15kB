\ ============================================================
\ Simple 32-BIT INTEGER LIBRARY FOR 16-BIT FORTH  
\ For ZAPTA'S "forth-engine" only
\ NOT for mecrisp-ice forth
\
\ by IgorM and Claude, DEC2026
\ Provided "as is," without warranties of any kind, either 
\ express or implied.
\
\ Cell size: 16 bits
\ Double representation: LOW HIGH
\ Signed representation: two's complement
\
\ Range: -2147483648 .. 2147483647
\
\ Arithmetic overflow: wraps modulo 2^32
\
\ All scratch variables are global.
\ Words are not reentrant.
\
\ Flags used in arithmetic are always normalised to 0/1
\ with "1 AND", so the library works whether true is -1
\ or 1 on the host system.
\ ============================================================

DECIMAL

\ Sign-bit mask (0x8000). Defined in HEX so it is a single
\ cell on every system, regardless of how 32768 is parsed.

HEX 8000 CONSTANT MSB DECIMAL

\ ------------------------------------------------------------
\ 1. VARIABLES
\ ------------------------------------------------------------

VARIABLE DLO1
VARIABLE DHI1
VARIABLE DLO2
VARIABLE DHI2
VARIABLE DSUM
VARIABLE DCARRY

VARIABLE UA
VARIABLE UB

\ Multiplication

VARIABLE MA_LO
VARIABLE MA_HI
VARIABLE MB_LO
VARIABLE MB_HI
VARIABLE MR_LO
VARIABLE MR_HI
VARIABLE MBIT
VARIABLE MCARRY

\ Division

VARIABLE DIVISOR
VARIABLE QLO
VARIABLE QHI
VARIABLE RLO
VARIABLE RHI
VARIABLE DBIT
VARIABLE INBIT
VARIABLE QCARRY
VARIABLE RCARRY
VARIABLE BORROW

\ Decimal printing

VARIABLE PLO
VARIABLE PHI
VARIABLE PCOUNT
VARIABLE PNEG
VARIABLE DIVSIGN
VARIABLE DIVNEG
VARIABLE DIVREM

\ Decimal output buffer (11 bytes)

VARIABLE DBUF 10 ALLOT


\ ============================================================
\ 2. ZERO COMPARISON WORDS
\ ============================================================

: 0<
    0 <
;

: 0>
    0 SWAP <
;


\ ============================================================
\ 3. UNSIGNED 16-BIT COMPARISON
\
\ ( a b -- flag )
\ ============================================================

: U<
    UB !
    UA !

    UA @ MSB AND
    UB @ MSB AND
    XOR 0= IF

        \ Same sign bit: signed compare gives the unsigned result

        UA @ UB @ <

    ELSE

        \ Different sign bits: a < b only if b has the high bit set

        UB @ MSB AND 0= 0=

    THEN
;


\ ============================================================
\ 4. DOUBLE STACK OPERATIONS
\ ============================================================

: DROP2
    DROP DROP
;

: DUP2
    OVER OVER
;

: DZERO
    0 0
;

: D1
    1 0
;


\ ============================================================
\ 5. DOUBLE ADDITION
\
\ ( lo1 hi1 lo2 hi2 -- lo hi )
\ ============================================================

: D+
    DHI2 ! DLO2 !
    DHI1 ! DLO1 !

    DLO1 @ DLO2 @ +
    DSUM !

    \ Carry out of the low word: sum < lo1 (unsigned)

    DSUM @ DLO1 @ U<
    1 AND
    DCARRY !

    DSUM @

    DHI1 @ DHI2 @ +
    DCARRY @ +
;


\ ============================================================
\ 6. DOUBLE NEGATION
\
\ ( lo hi -- -lo -hi )
\ ============================================================

: DNEGATE
    DHI1 ! DLO1 !

    DLO1 @ INVERT 1+
    DSUM !

    \ Carry into the high word only when lo = 0

    DLO1 @ 0=
    1 AND
    DCARRY !

    DSUM @

    DHI1 @ INVERT
    DCARRY @ +
;


\ ============================================================
\ 7. DOUBLE SUBTRACTION
\
\ ( a b -- a-b )
\ ============================================================

: D-
    DNEGATE D+
;


\ ============================================================
\ 8. DOUBLE ABSOLUTE VALUE
\ ============================================================

: DABS
    DUP 0< IF
        DNEGATE
    THEN
;


\ ============================================================
\ 9. DOUBLE ZERO TESTS
\ ============================================================

: D0=
    OR 0=
;

: D0<
    DROP 0<
;

\ Positive if hi > 0, or hi = 0 and lo <> 0

: D0>
    DUP 0> IF
        DROP2 -1
    ELSE
        0= SWAP 0= 0= AND
    THEN
;


\ ============================================================
\ 10. DOUBLE EQUALITY
\
\ ( lo1 hi1 lo2 hi2 -- flag )
\ ============================================================

: D=
    DHI2 ! DLO2 !
    DHI1 ! DLO1 !

    DHI1 @ DHI2 @ =
    DLO1 @ DLO2 @ =
    AND
;


\ ============================================================
\ 11. SIGNED DOUBLE COMPARISON
\
\ ( lo1 hi1 lo2 hi2 -- flag )
\ ============================================================

: D<
    DHI2 ! DLO2 !
    DHI1 ! DLO1 !

    DHI1 @ DHI2 @ = IF

        DLO1 @ DLO2 @ U<

    ELSE

        DHI1 @ DHI2 @ <

    THEN
;


\ ============================================================
\ 12. DOUBLE MULTIPLICATION
\
\ ( lo1 hi1 lo2 hi2 -- lo hi )
\
\ Result is the low 32 bits of the product.
\ Works for signed and unsigned operands.
\ ============================================================

: D*
    MB_HI ! MB_LO !
    MA_HI ! MA_LO !

    0 MR_LO !
    0 MR_HI !

    32 0 DO

        \ Add multiplicand if multiplier bit 0 is set

        MB_LO @ 1 AND IF

            MR_LO @ MR_HI @
            MA_LO @ MA_HI @
            D+

            MR_HI !
            MR_LO !

        THEN

        \ Shift multiplier right logically by one bit

        MB_HI @ 1 AND MBIT !

        MB_LO @ 32767 AND
        2 /
        MB_LO @ MSB AND IF
            16384 +
        THEN
        MBIT @ IF
            MSB +
        THEN
        MB_LO !

        MB_HI @ 32767 AND
        2 /
        MB_HI @ MSB AND IF
            16384 +
        THEN
        MB_HI !

        \ Shift multiplicand left by one bit

        MA_LO @ MSB AND
        0= 0= 1 AND
        MCARRY !

        MA_LO @ MA_LO @ +
        MA_LO !

        MA_HI @ MA_HI @ +
        MCARRY @ +
        MA_HI !

    LOOP

    MR_LO @
    MR_HI @
;


\ ============================================================
\ 13. UNSIGNED 32-BIT / 16-BIT DIVISION
\
\ ( lo hi divisor -- remainder qlo qhi )
\
\ Divisor must be nonzero.
\ Remainder is unsigned 16-bit.
\ ============================================================

: DRSUB

    RLO @ DIVISOR @ U<
    1 AND
    BORROW !

    RLO @ DIVISOR @ -
    RLO !

    RHI @ BORROW @ -
    RHI !

    QLO @ 1 OR
    QLO !
;


: DRCHECK

    RHI @ 0= IF

        RLO @ DIVISOR @ U< 0= IF
            DRSUB
        THEN

    ELSE

        DRSUB

    THEN
;


: DU/MOD

    DIVISOR !

    QHI ! QLO !

    0 RLO !
    0 RHI !

    \ 32-bit restoring long division

    32 0 DO

        \ Extract next dividend bit

        QHI @ MSB AND
        DBIT !

        \ Shift quotient left

        QLO @ MSB AND
        0= 0= 1 AND
        QCARRY !

        QLO @ QLO @ +
        QLO !

        QHI @ QHI @ +
        QCARRY @ +
        QHI !

        \ Shift remainder left and insert dividend bit

        RLO @ MSB AND
        0= 0= 1 AND
        RCARRY !

        DBIT @ IF
            1
        ELSE
            0
        THEN

        INBIT !

        RLO @ RLO @ +
        INBIT @ +
        RLO !

        RHI @ RHI @ +
        RCARRY @ +
        RHI !

        \ Subtract divisor when remainder >= divisor

        DRCHECK

    LOOP

    RLO @
    QLO @
    QHI @
;


\ ============================================================
\ 14. SIGNED 32-BIT / SIGNED 16-BIT DIVISION
\
\ ( lo hi divisor -- remainder qlo qhi )
\
\ Remainder has the sign of the dividend.
\ Quotient has the sign of dividend/divisor.
\ ============================================================

: D/MOD

    DIVISOR !

    QHI ! QLO !

    \ Save dividend sign

    QHI @ MSB AND
    0= 0= 1 AND
    DIVSIGN !

    \ Save divisor sign

    DIVISOR @ MSB AND
    0= 0= 1 AND
    DIVNEG !

    \ Absolute value of divisor

    DIVNEG @ IF
        DIVISOR @ NEGATE
        DIVISOR !
    THEN

    \ Absolute value of dividend

    DIVSIGN @ IF

        QLO @ QHI @ DNEGATE

        QHI !
        QLO !

    THEN

    \ Unsigned division

    QLO @ QHI @ DIVISOR @ DU/MOD

    PHI !
    PLO !
    DIVREM !

    \ Apply quotient sign

    DIVSIGN @ DIVNEG @ XOR IF

        PLO @ PHI @ DNEGATE

        PHI !
        PLO !

    THEN

    \ Apply remainder sign

    DIVSIGN @ IF

        DIVREM @ NEGATE

    ELSE

        DIVREM @

    THEN

    PLO @
    PHI @
;


\ ============================================================
\ 15. SIGNED DIVISION - QUOTIENT ONLY
\
\ ( lo hi divisor -- qlo qhi )
\ ============================================================

: D/
    D/MOD
    ROT DROP
;


\ ============================================================
\ 16. UNSIGNED 32-BIT DECIMAL PRINTING
\
\ ( lo hi -- )
\ ============================================================

: DU.

    PHI !
    PLO !

    0 PCOUNT !

    \ Extract decimal digits

    BEGIN

        PLO @ PHI @
        10 DU/MOD

        PHI !
        PLO !

        48 +
        DBUF PCOUNT @ +
        C!

        PCOUNT @ 1+
        PCOUNT !

        PLO @ PHI @ OR 0=

    UNTIL

    \ Print digits in reverse order

    PCOUNT @ 0 DO

        DBUF PCOUNT @ 1- I - +
        C@
        EMIT

    LOOP
;


\ ============================================================
\ 17. SIGNED 32-BIT DECIMAL PRINTING
\
\ ( lo hi -- )
\ ============================================================

: D.

    PHI !
    PLO !

    \ Check sign bit of high word

    PHI @ MSB AND
    0= 0= IF

        45 EMIT

        PLO @ PHI @ DNEGATE

        PHI !
        PLO !

    THEN

    PLO @ PHI @ DU.

;

VARIABLE TMPB

\ single to double, sign-extended   ( n -- lo hi )
: S>D
    DUP 0< IF -1 ELSE 0 THEN
;

\ helper: build a*10000 + b                 ( a b -- lo hi )
\ a and b must not be negative, b must be 0..9999
: #D
    TMPB !
    S>D 10000 S>D D*
    TMPB @ S>D D+
;

\ ============================================================
\ END OF 32-BIT INTEGER LIBRARY
\
\ Suggested tests (expected results):
\   65535 0 1 0 D+ D. cr            -> 65536
\   65535 0 65535 0 D* DU. cr       -> 4294836225 (stack: 1 65534)
\   65535 0 65535 0 D* D. cr        -> -131071 (same bits, read as signed)
\   0 -32768 D. cr                  -> -2147483648\
\
\   10 0 D4 D. cr                   \ prints 100000
\   12 3456 #D D. cr                \ prints 123456
\   1234 5678 #D DNEGATE D. cr      \ prints -12345678
\
\   4444 s>d 1234 s>d d* d. cr      \ 5483896  ok
\  -4444 s>d 1234 s>d d* d. cr      \ -5483896  ok
\   2222 s>d 2 d/ d. cr             \ 1111  ok
\
\   123 4567 #D 1234 d/ d. cr       \ 1000  ok
\
\   1234 5678 #D 1234 d/mod d. space . cr    \ 10004 742  ok
\
\ ============================================================