\ ============================================================
\ Simple 32-BIT INTEGER LIBRARY FOR 16-BIT FORTH  
\ For ZAPTA'S "forth-engine" only
\ NOT for mecrisp-ice forth
\
\ by IgorM and Claude, DEC2026
\ Provided "as is," without warranties of any kind, either 
\ express or implied.
\
\ ============================================================
\ ===== DOUBLE-INTEGER LIBRARY =====
\ Doubles are ( lo hi ). Assumes 16-bit cells, true = -1.
DECIMAL
: DBL ;                      \ marker, use FORGET DBL to remove

16 CONSTANT CELLBITS
2 CONSTANT CELLSZ
-32768 CONSTANT MSB          \ top bit of a cell

VARIABLE MA  VARIABLE MB
VARIABLE QQ  VARIABLE RR  VARIABLE DD
VARIABLE DN

\ ---- stack helpers ----
: 2SWAP ( a b c d -- c d a b )  ROT >R ROT R> ;
: 2OVER ( a b c d -- a b c d a b )  >R >R 2DUP R> R> 2SWAP ;

\ ---- conversion ----
: S>D ( n -- d )  DUP 0< ;
: D>S ( d -- n )  DROP ;

\ ---- memory ----
\ make a double variable with:  VARIABLE X 2 ALLOT
: 2! ( lo hi addr -- )  SWAP OVER CELLSZ + ! ! ;
: 2@ ( addr -- lo hi )  DUP @ SWAP CELLSZ + @ ;

\ ---- arithmetic ----
: D+ ( al ah bl bh -- sl sh )
  >R ROT OVER + DUP ROT U< NEGATE ROT + R> + ;
: DNEGATE ( d -- -d )  INVERT SWAP INVERT SWAP 1 0 D+ ;
: D- ( a b -- a-b )  DNEGATE D+ ;
: DABS ( d -- |d| )  DUP 0< IF DNEGATE THEN ;
: M+ ( d n -- d )  S>D D+ ;

: D2* ( d -- d*2 )  2* OVER 0< NEGATE + SWAP 2* SWAP ;
: D2/ ( d -- d/2 )  \ arithmetic shift right
  DUP 1 AND IF MSB ELSE 0 THEN    \ lo hi mask
  ROT 2/ 32767 AND OR             \ hi lo'
  SWAP 2/ ;

\ ---- comparison ----
: D0= ( d -- f )  OR 0= ;
: D0< ( d -- f )  NIP 0< ;
: D=  ( a b -- f )  ROT = >R = R> AND ;
: D<  ( a b -- f )
  ROT 2DUP = IF 2DROP U< ELSE SWAP < >R 2DROP R> THEN ;
: DU< ( a b -- f )
  ROT 2DUP = IF 2DROP U< ELSE SWAP U< >R 2DROP R> THEN ;
: DMAX ( a b -- max )  2OVER 2OVER D< IF 2SWAP THEN 2DROP ;
: DMIN ( a b -- min )  2OVER 2OVER D< 0= IF 2SWAP THEN 2DROP ;

\ ---- multiply / divide ----
: UM* ( u1 u2 -- ud )          \ shift-and-add, MSB first
  MB ! MA ! 0 0
  CELLBITS 0 DO
    D2*
    MB @ 0< IF MA @ 0 D+ THEN
    MB @ 2* MB !
  LOOP ;

: M* ( n1 n2 -- d )
  2DUP XOR 0< >R ABS SWAP ABS UM* R> IF DNEGATE THEN ;

: UM/MOD ( ud u -- rem quot )  \ restoring division
  DD ! RR ! QQ !
  CELLBITS 0 DO
    RR @ 0<                               \ carry out of remainder
    RR @ 2* QQ @ 0< NEGATE + RR !
    QQ @ 2* QQ !
    RR @ DD @ U< 0= OR
    IF RR @ DD @ - RR !  QQ @ 1+ QQ ! THEN
  LOOP
  RR @ QQ @ ;

: UD/MOD ( ud u -- rem uqlo uqhi )
  >R 0 R@ UM/MOD R> SWAP >R UM/MOD R> ;

: D/ ( d n -- d )
  2DUP XOR 0< >R               \ result is negative if signs differ
  ABS >R                       \ |n| out of the way
  DUP 0< IF DNEGATE THEN       \ |d|
  R>                           \ lo hi |n|
  >R 0 R@ UM/MOD               \ high cell first: lo rem1 qhi
  R> SWAP >R                   \ lo rem1 n   (R: qhi)
  UM/MOD                       \ rem2 qlo
  R>                           \ rem2 qlo qhi
  ROT DROP                     \ qlo qhi
  R> IF DNEGATE THEN ;
  
: UD/ ( lo hi u -- qlo qhi )
  >R 0 R@ UM/MOD               \ lo rem1 qhi
  R> SWAP >R                   \ lo rem1 u    (R: qhi)
  UM/MOD                       \ rem2 qlo
  R>                           \ rem2 qlo qhi
  ROT DROP ;                   \ qlo qhi

: UDM* ( lo hi u -- plo phi )     \ unsigned double * unsigned single
  >R R@ *                         \ lo (hi*u low cell)
  SWAP R> UM*                     \ hi*u  plo phi
  ROT + ;                         \ plo  phi+hi*u

: DM* ( lo hi n -- lo hi )        \ signed double * signed single
  2DUP XOR 0< >R                  \ result negative if signs differ
  ABS >R DUP 0< IF DNEGATE THEN R>
  UDM*
  R> IF DNEGATE THEN ;

\ ---- printing ----
: UD. ( ud -- )                 \ unsigned double
  0 DN !
  BEGIN
    10 UD/MOD
    DN @ 1+ DN !
    2DUP OR 0=
  UNTIL
  2DROP
  DN @ 0 DO 48 + EMIT LOOP
  SPACE ;

: D. ( d -- )                   \ signed double
  DUP 0< IF 45 EMIT DNEGATE THEN UD. ;

\ helper: build a*10000 + b                 ( a b -- lo hi )
\ a and b must not be negative, b must be 0..9999
: #D ( a b -- lo hi )      \ a*10000 + b, b in 0..9999
  SWAP 10000 UM*           \ b  a*10000 (lo hi)
  ROT 0 D+ ;               \ add b as a double

\ ============================================================
\ END OF 32-BIT INTEGER LIBRARY
\ ============================================================