\ forth.fs: the Forth system that runs on the CPU in cpu.v.
\
\ make-image.py turns this file into forth.hex (the RAM's starting contents)
\ and help.hex (the help text). Run it after changing this file:
\
\   python3 scripts/make-image.py
\
\ make-image.py says how this file is written. In short:
\
\   : NAME help        a word you can type, with its help text; its body
\     body ;           follows, up to ";"
\   :: NAME body ;     an internal word, which only the system uses
\   code NAME help     a word that is one CPU instruction (cpu.v)
\     parts ;
\   const, var, buffer a named number, cell or block of memory
\
\ A word's help text starts with its stack effect: ( before -- after ),
\ the values it takes from the top of the stack and the ones it leaves.
\ n is a number, u one that's never negative, a an address, c a character,
\ f a flag (0 is false, anything else true; the system gives -1 for true).
\
\ The dictionary: each word with a name has a header, then its code.
\   +0  link: the header of the word before it (0 for the first)
\   +2  its code's address
\   +4  its help text's address (0 for none)
\   +6  its name's length, 128 if it's immediate, 64 if compile-only
\   +7  its name, in capitals, then a 0 if needed to end on an even address
\
\ Modded by IgorM dec2026 - some words visibility for double, recogniser for double

help-text
Type words and numbers, separated by spaces, then press Enter.
Numbers go on the stack; words take their values from it.
ok means the line ran; "word ?" means a word wasn't found.
  2 3 + .        prints 5
  : SQUARE ( n -- n*n )  DUP * ;    makes a new word
  4 LED!         lights the LED red (2 green, 1 blue, 0 off)
SWITCHES . shows which DIP switches are on (1 S1, 2 S2, 4 S3, 8 S4).
WORDS lists the words, HELP <word> explains one.
SAVE keeps your words in flash; EMPTY forgets them.
Ctrl-C stops a word that runs forever.
end-help-text

\ ---------------------------------------------------------------------------
\ Addresses and numbers
\ ---------------------------------------------------------------------------

const UART-DATA $F000      \ Read: the next byte typed. Write: send a byte.
const UART-STATUS $F002    \ Bit 0: a byte has arrived. Bit 1: sending.
const LED-PORT $F010       \ Bit 2 red, bit 1 green, bit 0 blue.
const SWITCH-PORT $F014    \ Bit 0 is S1, up to bit 3: 1 when on.
const FLASH-DATA $F020     \ Write: send a byte to the flash; read: its reply.
const FLASH-CTRL $F022     \ Bit 0 selects the flash, bit 1 busy, bit 15 has flash.
const MS-COUNT $F030       \ Milliseconds since the start.
const HELP-INTRO $8000     \ The help text HELP prints on its own.
const TIB $1F00            \ The line you type (126 characters at most).
const WBUF $1F80           \ The word being read, in capitals.
const DICT-END $1F00       \ Your words end below the line you type.
const FLASH-BLOCK 16       \ Saved words are at 1 MB into the flash ($100000),
                           \ far past the FPGA's design at its start.
const EXIT-CODE $700C      \ The CPU instruction that returns from a word.
const UNLOOP-CODE $6008    \ The one that drops a DO loop's two values.
const MARKER $5346         \ "FS": the flash holds saved words.

\ ---------------------------------------------------------------------------
\ Variables
\ ---------------------------------------------------------------------------

var DP              \ The end of the dictionary: where the next word goes.
var LATEST          \ The newest word's header.
var STATE           \ 0 while running what you type, -1 while compiling.
var BASE            \ The number base: 10 or 16.
var >IN             \ Where the reader is in the typed line.
var #TIB            \ How many characters the typed line has.
var WSTART          \ Where the last word read starts in the typed line.
var THIS-WORD       \ The header of the word being compiled.
var LAST-KEY        \ The last key, to take CR LF as one Enter.
var GREETED         \ -1 once the greeting has been shown.
var LOADED          \ 1 + the number of saved words loaded at the start.
var FENCE           \ The end of the system's own words.
var KERNEL-LATEST   \ The system's newest word.
var KERNEL-ID       \ A checksum of the system, so saved words load only
                    \ into the system they were saved from.
var DIVISOR         \ U/MOD's divisor.
var DLO             \ The double being read: low cell,
var DHI             \ and high cell.
buffer SAVE-HEADER 16   \ What the flash holds before the saved words:
                        \ marker, kernel id, size, newest word, checksum.

\ ---------------------------------------------------------------------------
\ Words that are one CPU instruction
\ ---------------------------------------------------------------------------

code DUP ( n -- n n ) copies the top value
  T d+1 ;
code DROP ( n -- ) drops the top value
  N d-1 ;
code SWAP ( a b -- b a ) swaps the top two values
  N T->N ;
code OVER ( a b -- a b a ) copies the second value to the top
  N d+1 ;
code NIP ( a b -- b ) drops the second value
  T d-1 ;
code DEPTH ( -- n ) how many values are on the stack
  depth d+1 ;
code + ( a b -- a+b ) adds
  T+N d-1 ;
code - ( a b -- a-b ) subtracts
  N-T d-1 ;
code AND ( a b -- c ) bitwise and
  T&N d-1 ;
code OR ( a b -- c ) bitwise or
  T|N d-1 ;
code XOR ( a b -- c ) bitwise exclusive or
  T^N d-1 ;
code INVERT ( a -- b ) flips every bit
  ~T ;
code = ( a b -- f ) true if a equals b
  N=T d-1 ;
code < ( a b -- f ) true if a is less than b
  N<T d-1 ;
code 0= ( n -- f ) true if n is 0
  T=0 ;
code @ ( a -- n ) reads the cell at address a
  [T] ;
code C@ ( a -- c ) reads the byte at address a
  c[T] ;
code ! ( n a -- ) writes n to the cell at address a
  NN N->[T] d-2 ;
code C! ( c a -- ) writes c to the byte at address a
  NN N->c[T] d-2 ;
code I ( -- n ) the DO loop's counter
  R d+1 ;
compile-only

code >R ( n -- ) moves n to the return stack
  N d-1 r+1 ;
compile-only
code R> ( -- n ) moves a value back from the return stack
  R d+1 r-1 ;
compile-only
code R@ ( -- n ) copies the top of the return stack
  R d+1 ;
compile-only
code U< ( a b -- f ) true if a is less than b, both unsigned
  Nu<T d-1 ;
code 2* ( n -- n*2 ) doubles
  T2* ;
code 2/ ( n -- n/2 ) halves, keeping the sign
  T2/ ;
code 2DROP ( a b -- ) drops the top two values
  NN d-2 ;

\ ---------------------------------------------------------------------------
\ Stack and arithmetic
\ ---------------------------------------------------------------------------

: ROT ( a b c -- b c a ) brings the third value to the top
  >R SWAP R> SWAP ;
: ?DUP ( n -- n n | 0 ) copies the top value unless it's 0
  DUP IF DUP THEN ;
: 2DUP ( a b -- a b a b ) copies the top two values
  OVER OVER ;
: 0< ( n -- f ) true if n is negative
  0 < ;
: > ( a b -- f ) true if a is greater than b
  SWAP < ;
: 1+ ( n -- n+1 ) adds 1
  1 + ;
: 1- ( n -- n-1 ) subtracts 1
  1 - ;
: NEGATE ( n -- -n ) changes the sign
  0 SWAP - ;
: ABS ( n -- u ) the value without its sign
  DUP 0< IF NEGATE THEN ;
: MIN ( a b -- n ) the smaller value
  2DUP > IF SWAP THEN DROP ;
: MAX ( a b -- n ) the larger value
  2DUP < IF SWAP THEN DROP ;
: * ( a b -- a*b ) multiplies
  0 SWAP 16 0 DO >R 2* R> DUP 0< IF >R OVER + R> THEN 2* LOOP DROP NIP ;

\ ( u d -- remainder quotient ), unsigned, one bit at a time.
:: U/MOD
  DIVISOR ! 0 SWAP 16 0 DO
    OVER 0< >R >R 2* R> DUP 0< IF SWAP 1+ SWAP THEN 2* SWAP
    DUP DIVISOR @ U< 0= R> OR IF DIVISOR @ - SWAP 1+ ELSE SWAP THEN
  LOOP ;
\ ( n d -- remainder quotient ), signed: the quotient rounds toward 0.
:: /MOD
  2DUP XOR >R OVER >R ABS SWAP ABS SWAP U/MOD
  R> 0< IF SWAP NEGATE SWAP THEN R> 0< IF NEGATE THEN ;
: / ( a b -- a/b ) divides, rounding toward 0
  /MOD NIP ;
: MOD ( a b -- n ) the remainder of a / b
  /MOD DROP ;

\ ---------------------------------------------------------------------------
\ Terminal
\ ---------------------------------------------------------------------------

: KEY ( -- c ) waits for a key and gives its code
  BEGIN UART-STATUS @ 1 AND UNTIL UART-DATA @ ;
: EMIT ( c -- ) prints the character with code c
  BEGIN UART-STATUS @ 2 AND 0= UNTIL UART-DATA ! ;
: CR ( -- ) starts a new line
  13 EMIT 10 EMIT ;
: SPACE ( -- ) prints a space
  32 EMIT ;
:: COUNT DUP 1+ SWAP C@ ;
\ ( a n -- ) prints n characters from address a.
:: TYPE BEGIN DUP WHILE SWAP DUP C@ EMIT 1+ SWAP 1- REPEAT 2DROP ;
\ ( a -- ) prints the text at a, up to a 0 byte; a 10 starts a new line.
:: TYPE0
  BEGIN DUP C@ ?DUP WHILE DUP 10 = IF DROP CR ELSE EMIT THEN 1+ REPEAT DROP ;

\ ---------------------------------------------------------------------------
\ Numbers
\ ---------------------------------------------------------------------------

: HEX ( -- ) numbers in hexadecimal from now on
  16 BASE ! ;
: DECIMAL ( -- ) numbers in decimal from now on
  10 BASE ! ;
:: DIGIT DUP 9 > IF 7 + THEN 48 + ;
:: (U.) BASE @ U/MOD ?DUP IF (U.) THEN DIGIT EMIT ;
: U. ( u -- ) prints a number that's never negative
  (U.) SPACE ;
: . ( n -- ) prints a number
  DUP 0< IF 45 EMIT NEGATE THEN U. ;

\ ---------------------------------------------------------------------------
\ Memory and the dictionary
\ ---------------------------------------------------------------------------

: HERE ( -- a ) where the next word or value goes
  DP @ ;
:: ROOM? HERE DICT-END U< 0= IF ." no room for more words" ABORT THEN ;
: , ( n -- ) puts n in the next cell, at HERE
  ROOM? HERE ! 2 DP +! ;
: C, ( c -- ) puts c in the next byte, at HERE
  ROOM? HERE C! 1 DP +! ;
: ALLOT ( n -- ) reserves n bytes at HERE
  DP +! ;
: +! ( n a -- ) adds n to the cell at address a
  DUP @ ROT + SWAP ! ;
:: ALIGNED 1+ -2 AND ;
:: ALIGN HERE ALIGNED DP ! ;

\ ---------------------------------------------------------------------------
\ Reading the typed line
\ ---------------------------------------------------------------------------

:: MORE? >IN @ #TIB @ < ;
:: TIB-CHAR TIB >IN @ + C@ ;
:: UPPER DUP 97 < 0= OVER 122 > 0= AND IF 32 - THEN ;
:: SKIP-SPACES BEGIN MORE? IF TIB-CHAR 33 < ELSE 0 THEN WHILE 1 >IN +! REPEAT ;
\ ( -- a n ) the next word, in capitals, in WBUF (its first 31 characters).
:: PARSE-WORD
  SKIP-SPACES >IN @ WSTART ! 0
  BEGIN MORE? IF TIB-CHAR 32 > ELSE 0 THEN WHILE
    DUP 31 < IF TIB-CHAR UPPER OVER WBUF + C! 1+ THEN 1 >IN +!
  REPEAT WBUF SWAP ;
\ ( c -- a n ) the text after the next character, up to c, as typed.
:: PARSE
  1 >IN +! TIB >IN @ + SWAP 0 SWAP
  BEGIN MORE? IF DUP TIB-CHAR = 0= ELSE 0 THEN WHILE
    SWAP 1+ SWAP 1 >IN +!
  REPEAT DROP 1 >IN +! ;
\ ( c -- n f ) c's value as a digit, and true if it's one in BASE.
:: DIGIT? 48 - DUP 9 > IF 7 - DUP 10 < IF DROP -1 THEN THEN DUP BASE @ U< ;
\ ( a n -- value -1 | x 0 ) the number in a word, if it is one.
:: NUMBER?
  OVER C@ 45 = DUP >R IF 1- SWAP 1+ SWAP THEN
  DUP 0= IF 2DROP R> DROP 0 0 EXIT THEN
  0 ROT ROT BEGIN DUP WHILE
    OVER C@ DIGIT? 0= IF 2DROP 2DROP R> DROP 0 0 EXIT THEN
    >R ROT BASE @ * R> + ROT ROT 1- SWAP 1+ SWAP
  REPEAT 2DROP R> IF NEGATE THEN -1 ;
\ ( al ah bl bh -- sl sh ) adds two doubles.
:: DN+ >R ROT OVER + DUP ROT U< NEGATE ROT + R> + ;
:: DNEG INVERT SWAP INVERT SWAP 1 0 DN+ ;
\ ( digit -- ) DLO DHI = DLO DHI * BASE + digit
:: ACC*B+
  >R DLO @ DHI @
  BASE @ 1- 0 DO DLO @ DHI @ DN+ LOOP
  R> 0 DN+ DHI ! DLO ! ;
\ ( a n -- lo hi -1 | 0 ) a number ending in ".", such as -12345678.
:: DNUMBER?
  DUP 2 < IF 2DROP 0 EXIT THEN
  2DUP + 1- C@ 46 = 0= IF 2DROP 0 EXIT THEN
  1- 0 DLO ! 0 DHI !
  OVER C@ 45 = DUP >R IF 1- SWAP 1+ SWAP THEN
  DUP 0= IF 2DROP R> DROP 0 EXIT THEN
  BEGIN DUP WHILE
    OVER C@ DIGIT? 0= IF DROP 2DROP R> DROP 0 EXIT THEN
    ACC*B+ 1- SWAP 1+ SWAP
  REPEAT 2DROP
  DLO @ DHI @ R> IF DNEG THEN -1 ;

\ ---------------------------------------------------------------------------
\ Finding words
\ ---------------------------------------------------------------------------

:: >CODE 2 + @ ;
:: >HELP 4 + @ ;
:: >NAME 6 + ;
:: FLAGS 6 + C@ ;
:: .NAME >NAME COUNT 31 AND TYPE ;
\ ( a n header -- f ) true if the word at header has the name a n.
:: SAME?
  >NAME COUNT 31 AND ROT OVER = 0= IF 2DROP DROP 0 EXIT THEN
  BEGIN DUP WHILE
    >R OVER C@ OVER C@ = 0= IF R> DROP 2DROP 0 EXIT THEN
    1+ SWAP 1+ SWAP R> 1-
  REPEAT DROP 2DROP -1 ;
\ ( a n -- header | 0 ) the newest word with the name a n.
:: FIND
  LATEST @ BEGIN DUP WHILE
    >R 2DUP R@ SAME? IF 2DROP R> EXIT THEN R> @
  REPEAT NIP NIP ;

\ ---------------------------------------------------------------------------
\ The compiler
\ ---------------------------------------------------------------------------

\ ( code -- ) adds a call to a word's code to the word being compiled. A
\ system word that is one instruction is copied in, instead of called.
:: COMPILE,
  DUP FENCE @ U< IF
    DUP @ DUP $E000 AND $6000 = IF
      DUP $1000 AND IF NIP $EFF3 AND , EXIT THEN
      OVER 2 + @ EXIT-CODE = IF NIP , EXIT THEN
    THEN DROP
  THEN 2/ $4000 OR , ;
\ ( n -- ) adds code that puts n on the stack.
:: LITERAL DUP 0< IF INVERT $8000 OR , $6380 , ELSE $8000 OR , THEN ;
:: DLITERAL SWAP LITERAL LITERAL ;
:: CHARS, BEGIN DUP WHILE SWAP DUP C@ C, 1+ SWAP 1- REPEAT 2DROP ;
\ Reads a name and makes its header; LINK-WORD makes it findable.
:: HEADER
  PARSE-WORD DUP 0= IF ." name missing" ABORT THEN 31 MIN
  ALIGN HERE THIS-WORD ! LATEST @ , 0 , 0 , DUP C, CHARS, ALIGN
  STACK-COMMENT HERE THIS-WORD @ 2 + ! ;
\ A ( ... ) right after a new word's name becomes its help text.
:: STACK-COMMENT
  >IN @ PARSE-WORD 1 = SWAP C@ 40 = AND IF
    DROP HERE THIS-WORD @ 4 + ! 40 C, 32 C, 41 PARSE CHARS, 41 C, 0 C, ALIGN
  ELSE >IN ! THEN ;
:: LINK-WORD THIS-WORD @ LATEST ! ;
\ ( a -- ) points the branch at a to HERE.
:: RESOLVE HERE 2/ SWAP +! ;

: : ( -- ) starts a new word: : NAME ( stack ) words ;
  HEADER -1 STATE ! ;
: ; ( -- ) ends a new word
  EXIT-CODE , LINK-WORD 0 STATE ! ;
immediate compile-only
: VARIABLE ( -- ) makes a variable: VARIABLE NAME, then NAME gives its address
  HEADER HERE 4 + LITERAL EXIT-CODE , 0 , LINK-WORD ;
: CONSTANT ( n -- ) makes a constant: 5 CONSTANT NAME, then NAME gives 5
  HEADER LITERAL EXIT-CODE , LINK-WORD ;

: IF ( f -- ) runs what follows only if f is true: IF ... ELSE ... THEN
  HERE $2000 , ;
immediate compile-only
: ELSE ( -- ) what IF runs when its value is false
  HERE 0 , SWAP RESOLVE ;
immediate compile-only
: THEN ( -- ) ends IF
  RESOLVE ;
immediate compile-only
: BEGIN ( -- ) starts a loop: BEGIN ... UNTIL or BEGIN ... AGAIN
  HERE ;
immediate compile-only
: UNTIL ( f -- ) goes back to BEGIN until f is true
  2/ $2000 OR , ;
immediate compile-only
: AGAIN ( -- ) goes back to BEGIN, forever (Ctrl-C stops it)
  2/ , ;
immediate compile-only
: DO ( limit start -- ) counts from start to limit-1: 10 0 DO I . LOOP
  ['] SWAP COMPILE, ['] >R COMPILE, ['] >R COMPILE, HERE ;
immediate compile-only
: LOOP ( -- ) adds 1 to I and goes back to DO until I reaches the limit
  ['] R> COMPILE, 1 LITERAL ['] + COMPILE, ['] R@ COMPILE, ['] OVER COMPILE,
  ['] >R COMPILE, ['] = COMPILE, 2/ $2000 OR , UNLOOP-CODE , ;
immediate compile-only

\ ---------------------------------------------------------------------------
\ Text and comments
\ ---------------------------------------------------------------------------

\ Prints the text compiled after the call to it, then goes on after it.
:: (.") R> DUP COUNT TYPE DUP C@ + 1+ ALIGNED >R ;
: ." ( -- ) prints the text up to the next ": ." Hello"
  STATE @ IF ['] (.") COMPILE, 34 PARSE DUP C, CHARS, ALIGN
  ELSE 34 PARSE TYPE THEN ;
immediate
: ( ( -- ) a comment, up to the next )
  41 PARSE 2DROP ;
immediate
: \ ( -- ) a comment, up to the end of the line
  #TIB @ >IN ! ;
immediate

\ ---------------------------------------------------------------------------
\ The interpreter
\ ---------------------------------------------------------------------------

\ ( a n -- ) the last word read wasn't found: says so, as it was typed.
:: ERROR-WORD 2DROP TIB WSTART @ + >IN @ WSTART @ - TYPE ."  ?" ABORT ;
:: EXECUTE >R ;
\ ( header -- ) runs a word, or compiles it while compiling.
:: RUN-WORD
  DUP FLAGS STATE @ IF
    128 AND IF >CODE EXECUTE ELSE >CODE COMPILE, THEN
  ELSE
    64 AND IF .NAME ."  works only inside : ... ;" ABORT THEN >CODE EXECUTE
  THEN ;
:: RUN-NUMBER
  2DUP DNUMBER? IF
    >R >R 2DROP R> R> STATE @ IF DLITERAL THEN
  ELSE 2DUP NUMBER? IF NIP NIP STATE @ IF LITERAL THEN
  ELSE DROP ERROR-WORD THEN THEN ;
:: INTERPRET
  BEGIN PARSE-WORD DUP WHILE
    2DUP FIND ?DUP IF NIP NIP RUN-WORD ELSE RUN-NUMBER THEN
  REPEAT 2DROP ;
\ Reads a line into TIB, showing what's typed. Enter is CR, LF or CR LF.
:: ACCEPT
  0 BEGIN
    KEY DUP 10 = LAST-KEY @ 13 = AND IF DROP 0 THEN DUP LAST-KEY !
    DUP 13 = OVER 10 = OR IF DROP #TIB ! 0 >IN ! EXIT THEN
    DUP 9 = IF DROP 32 THEN
    DUP 8 = OVER 127 = OR IF DROP DUP IF 1- 8 EMIT SPACE 8 EMIT THEN 0 THEN
    DUP 32 < OVER 126 > OR IF DROP ELSE
      OVER 126 < IF DUP EMIT OVER TIB + C! 1+ ELSE DROP THEN
    THEN
  AGAIN ;
:: GREETING
  ." Forth on the UPduino 2.0. Type HELP for help."
  LOADED @ ?DUP IF CR ." Saved words loaded: " 1- . THEN ;
\ After Enter: a space between the typed line and what it prints, or the
\ greeting on the first Enter. An empty line gets no space, so its ok
\ starts the line.
:: ENTER GREETED @ IF #TIB @ IF SPACE THEN ELSE -1 GREETED ! CR GREETING CR THEN ;
:: PROMPT STATE @ IF ." compiled" ELSE ." ok" THEN CR ;
:: CLEAR-STACK BEGIN DEPTH WHILE DROP REPEAT ;
:: QUIT 0 STATE ! BEGIN ACCEPT ENTER INTERPRET PROMPT AGAIN ;
:: ABORT CLEAR-STACK STATE @ IF THIS-WORD @ DP ! THEN CR QUIT ;

\ ---------------------------------------------------------------------------
\ The board
\ ---------------------------------------------------------------------------

: LED! ( n -- ) lights the LED: 4 red, 2 green, 1 blue, added up; 0 off
  LED-PORT ! ;
: SWITCHES ( -- n ) which DIP switches are on: 1 S1, 2 S2, 4 S3, 8 S4, added up
  SWITCH-PORT @ ;
: MS ( n -- ) waits n milliseconds
  MS-COUNT @ + BEGIN DUP MS-COUNT @ - 1 < UNTIL DROP ;

\ ---------------------------------------------------------------------------
\ The flash memory (a W25Q-style SPI flash)
\ ---------------------------------------------------------------------------

\ Saved words are at flash address $100000: 16 bytes of SAVE-HEADER, then
\ from $100100 the bytes from FENCE to HERE, as they are in RAM. The marker
\ is written last, so a SAVE that's cut short leaves nothing to load.

:: FLASH? FLASH-CTRL @ 0< ;
:: SELECT 1 FLASH-CTRL ! ;
:: DESELECT 0 FLASH-CTRL ! ;
\ ( c -- c' ) sends a byte to the flash and gives the byte that came back.
:: SPI FLASH-DATA ! BEGIN FLASH-CTRL @ 2 AND 0= UNTIL FLASH-DATA @ ;
:: COMMAND SELECT SPI DROP ;
:: HIGH-BYTE 8 0 DO 2/ LOOP 255 AND ;
:: SEND-ADDRESS FLASH-BLOCK SPI DROP DUP HIGH-BYTE SPI DROP 255 AND SPI DROP ;
:: WAIT-FLASH BEGIN 5 COMMAND 0 SPI DESELECT 1 AND 0= UNTIL ;
:: WRITE-ENABLE 6 COMMAND DESELECT ;
:: WAKE-FLASH 171 COMMAND DESELECT 20 0 DO LOOP ;
:: ERASE-SECTOR WRITE-ENABLE 32 COMMAND SEND-ADDRESS DESELECT WAIT-FLASH ;
:: SAVE-SIZE HERE FENCE @ - ;
:: ERASE-ALL 0 ERASE-SECTOR SAVE-SIZE 256 + 4096 > IF 4096 ERASE-SECTOR THEN ;
:: CHECKSUM 0 FENCE @ BEGIN DUP HERE U< WHILE DUP @ ROT + SWAP 2 + REPEAT DROP ;
\ ( a flash-address n -- ) writes n bytes, within one 256-byte page.
:: PROGRAM
  WRITE-ENABLE 2 COMMAND SWAP SEND-ADDRESS
  BEGIN DUP WHILE SWAP DUP C@ SPI DROP 1+ SWAP 1- REPEAT 2DROP
  DESELECT WAIT-FLASH ;
:: PROGRAM-ALL
  SAVE-HEADER 0 16 PROGRAM
  FENCE @ 256 BEGIN OVER HERE U< WHILE
    OVER HERE SWAP - 256 MIN >R 2DUP R@ PROGRAM R@ + SWAP R> + SWAP
  REPEAT 2DROP ;
: SAVE ( -- ) keeps your words in flash, to load when the board starts
  FLASH? 0= IF ." no flash on this board " EXIT THEN
  ALIGN WAKE-FLASH
  -1 SAVE-HEADER ! KERNEL-ID @ SAVE-HEADER 2 + ! SAVE-SIZE SAVE-HEADER 4 + !
  LATEST @ SAVE-HEADER 6 + ! CHECKSUM SAVE-HEADER 8 + !
  ERASE-ALL PROGRAM-ALL MARKER SAVE-HEADER ! SAVE-HEADER 0 2 PROGRAM
  ." saved " ;
\ ( a flash-address n -- ) reads n bytes from the flash to a.
:: READ-BYTES
  >R 3 COMMAND SEND-ADDRESS R>
  BEGIN DUP WHILE 0 SPI ROT DUP >R C! R> 1+ SWAP 1- REPEAT 2DROP DESELECT ;
:: SAVE-OK?
  SAVE-HEADER 0 16 READ-BYTES
  SAVE-HEADER @ MARKER = SAVE-HEADER 2 + @ KERNEL-ID @ = AND
  SAVE-HEADER 4 + @ DICT-END FENCE @ - U< AND ;
:: COUNT-WORDS
  0 LATEST @ BEGIN DUP KERNEL-LATEST @ = 0= WHILE @ SWAP 1+ SWAP REPEAT DROP ;
:: LOAD-SAVED
  FLASH? 0= IF EXIT THEN WAKE-FLASH SAVE-OK? 0= IF EXIT THEN
  FENCE @ 256 SAVE-HEADER 4 + @ READ-BYTES
  FENCE @ SAVE-HEADER 4 + @ + DP !
  CHECKSUM SAVE-HEADER 8 + @ = IF
    SAVE-HEADER 6 + @ LATEST ! COUNT-WORDS 1+ LOADED !
  ELSE FENCE @ DP ! THEN ;
: EMPTY ( -- ) forgets all your words, and erases the saved ones
  FENCE @ DP ! KERNEL-LATEST @ LATEST !
  FLASH? IF WAKE-FLASH 0 ERASE-SECTOR ." erased "
  ELSE ." no flash on this board " THEN ;

\ ---------------------------------------------------------------------------
\ The system
\ ---------------------------------------------------------------------------

: FORGET ( -- ) forgets a word of yours and every word made after it
  PARSE-WORD 2DUP FIND ?DUP 0= IF ERROR-WORD THEN NIP NIP
  DUP FENCE @ U< IF DROP ." can't forget the system's words" ABORT THEN
  DUP DP ! @ LATEST ! ;
: WORDS ( -- ) lists the words, the newest first
  CR 0 LATEST @ BEGIN DUP WHILE
    SWAP OVER >NAME C@ 31 AND 1+ + DUP 64 > IF
      CR DROP OVER >NAME C@ 31 AND 1+
    THEN SWAP DUP .NAME SPACE @
  REPEAT 2DROP CR ;
: HELP ( -- ) explains Forth, or a word: HELP DUP
  PARSE-WORD DUP 0= IF 2DROP CR HELP-INTRO TYPE0 EXIT THEN
  2DUP FIND ?DUP 0= IF ERROR-WORD THEN NIP NIP
  CR DUP .NAME SPACE >HELP ?DUP IF TYPE0 ELSE ." your word, no description" THEN
  CR ;

\ Where the CPU starts, and where Ctrl-C sends it.
:: COLD LOAD-SAVED QUIT ;
:: BREAK DESELECT CR ." stopped" ABORT ;

set DP here
set FENCE here
set LATEST latest
set KERNEL-LATEST latest
set BASE 10
set KERNEL-ID kernel-id