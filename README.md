# UPduino/Spartan6 FPGA Mecrisp-Ice Forth with full 15kB/16kB of block ram

## An experimental version of the Mecrisp-Ice Forth running on the J1a 16bit processor on UPduino v1/2/3 and Spartan6 boards.

NEW: Complete setup for a build with ISE14.7 IDE for a Spartan6 SLX9 board.

Complete setup for a build with openLogix IDE under Win11.

Complete setup for a build with Apio tools under Win10/Win11.

Complete setup for a build with IceStorm tools under Linux.

Includes the essential files for a build with IceCube2 and Radiant and UPduino v1/2/3 boards (Lattice iCE40UP5k).

## News

Added:   4 x 16kWords od Single Port RAM (SPRAM)

Added:   8 interrupts (4 external) with a priority encoder and an interrupt enable/disable mask

Added:   "TEK4010/4014 Vector Graphics Library"

Added:   "48bit Floating Point Library"

Added:   "millis" and friends (based on the hw timer1 interrupt)

## Build

The build does not require any other tools except the IceCube2, Radiant, IceStorm, Apio or OpenLogix.
The ram's verilog source includes the nucleus.fs image already (the Mecrisp-Ice Forth 1.2).

Note: The UPduino v1.0 board requires a much better decoupling and pcb layout..

Update 1-DEC-2026: Works under the openLogix IDE (upduino31 board) in win11.

Update 1-FEB-2018: Tested with 24MHz (48/2) internal oscillator under the IceCube2 and Radiant. 
Oscillator's frequency is 23.960MHz with +/-30kHz jitter (at ambient temperature). Works fine.

Update 16-JAN-2018: Works under the IceCube2 with PLL at 30MHz, the v1.0 board has been enhanced with a better decoupling.
Under the IceStorm it works fine at 20MHz external clock.

Modifications done:

1. full 15kB of block ram availbale for the Forth now
2. changes for load/save with UPduino (save/load into the onboard bitstream SPI flash, the "Files")
3. experiments with linear io addressing (instead of one-hot)
4. experiments with 48bit ticks, atomic timestamp with "now"
5. millis with hw timer1 interrupt (works with 100kHz interrupt freq too)
6. the ram_test.v prepared for IceCube2 and IceStorm (includes the nucleus.fs image)
7. etc.

With the IceCube2/Radiant:

1. create a project
2. copy the icecube version verilog files into the project (as the source files)
3. copy the /ram directory into the project
4. build the bitstream (size ~383 PLBs, and the timing estimate ~31.5MHz)
5. flash the bitstream into the UPduino's SPI flash (with your preffered method)
6. upload the "basisdefinition15k.fs"
7. option: upload the "floating_point_lib.fs" when required
8. "3 save" - it saves the current dictionary into the onboard SPI flash, the File #3
9. upon Reset the Mecrisp Forth always loads itself from the File #3 (when not empty).

With the IceStorm:

0. you must have the latest yosys/arachne-pnr/icestorm tools installed (see the IceStorm project)
1. copy the icestorm version files into a directory
2. cd to the directory and build it with sh compile
3. upload the bitstream j1a0.bin into the SPI flash (with your preffered method).

With the Apio:

0. you must have the Apio installed
1. copy the Apio version files into a directory
2. cd to the directory and build it with "apio build"
3. details with "apio report -v".

With the openLogix IDE and UPduino v2.0 and higher:

0. you must have the openLogix IDE installed
1. copy the openLogix version files into a working directory
2. modify the line in the upduino31.json to : "usb": {"vid": "0403", "pid": "6014"},
3. use upduino31 board
4. use the IDE to build and upload the bitstream into the fpga
5. uploading and running the bitstream tested OK with v2.0 board.

With the Xilinx ISE14.7 IDE and Spartan6 SLX9 board:

0. you must have the ISE14.7 IDE installed
1. TBD - see the changes in the verilog
2. uploading and running the bitstream tested OK with a SLX9 board.

## Single Port RAM (UPduino boards only)

You may now use 4 x 16kWords of FPGA internal single port ram, called SPRAM.

Note: The Forth address is a 16bits word. The SPRAM hw range is 14bits only (0..$3FFF).
Here the address range wraps around when the 2 higher address bits are used (4 mirrors).

See the "spram.fs" with the examples how to write/read the 4 banks of sram memory.

```
$ABCD $3000 spramwr0   \ writes $ABCD to the Bank0, address $3000
$3000 spramrd0 .x      \ reads and prints out data from the Bank0, address $3000
$7777 $1000 spramwr3   \ writes $7777 to the Bank3, address $1000
$1000 spramrd3 .x      \ reads and prints out data from the Bank3, address $1000
```

## Interrupts

There are 8 interrupts now, INT_7 (bit 7) with the highest priority, INT_0 the lowest one. The "eint" and "dint" 
are global, and the particular interrupt can be enabled/disabled via the interrupt mask register, ie.:
```
$80 intmask!     \ enable the highest interrupt (INT_7 Timer1)
intmask@ .x      \ 0080 read the int mask reg
$00 intmask!     \ disable the highest interrupt (INT_7 Timer1)
dint             \ global int disable
eint             \ global int enable
```
All pending interrupts are being processed, the higher priority first.
Note: there are ..duino sketches with patterns generators used with the interrupt's testing. So far 5 concurrently
firing random interrupts (INT_7 millis, and 4 exernal rising edge sensitive INT_0-3) with 4usecs period are processed
without a lost (ISRs are simple double counters counting the pulses). See the test results.

## Load/Save

You may Save your complete current dictionary into a "File", with the File number higher than #2 
with "save" (ie. "7 save") anytime during the session.

A File size here is always 64kB and the Files #0, #1 and #2 are used for the fpga bitstream (!).

The File #3 is special - when not empty mecrisp Loads the dictionary from there upon reset or power-on.

You may Load a dictionary manually from any File higher than #2 with "load" (ie. "7 load") anytime during the session.

The save/load always works with complete 15kB - the content of entire bram.

Upon reset or power-on the Mecrisp Forth always loads a dictionary from the File #3 (when not empty) by default.

In order to start with your complete current disctionary do Save the dictiobnary to the File #3.

Note: Mind the UPduino's SPI flash is only 4MB large (thus there is 61 Files available).

## Serial console

The best Serial settings for the fastest upload: 115k2, 8n2 (2 stopbits) with interrupt disabled (dint).

With ie. TeraTerm: set LF/LF, 50ms line tx delay, when 8n1 is used set char tx delay to 1ms.

When interrupt is enabled (eint) always use 1ms char delay.

You may change the baudrate in the uart.v (see the params - cpu freq and baudrate).

The RGB led indicates the RX/TX activity (blue/green).

## More info

For more information on the Mecrisp-Ice, the J1a CPU, the UPduino boards and the IceStorm, the Apio and the openLogix IDE you may see:

http://mecrisp.sourceforge.net/

https://github.com/jamesbowman/swapforth

http://www.latticesemi.com/en/Products/DevelopmentBoardsAndKits/GnarlyGreyUPDuinoBoard.aspx

https://github.com/cliffordwolf/icestorm

https://fpgawars.github.io/apio/docs/quick-start/

https://www.openlogix.org/logix-ide/tutorial/


```
Mecrisp-Ice 1.2

 ok.
 
words falog f** flog fln (log) fraction integer> >integer lbase epsilon fexp ^fraction 
^integer (!) d>u d0< fpow fatan2 facos fasin (fasin) fatan dom2|3 dom3 dom2 (fatan) (taylor2) 
2degrees ftan fsincos fcos fsin >range -taylor +taylor (taylor) >taylor rad>deg deg>rad e pi 
F# (f#) _f# F.S fd abort" FVARIABLE FCONSTANT >FLOAT -trailing flfrac flexp flint fdigit? flgood 
fsign FSQRT d< FE. FS. (E.) R. F. (F.) fsplit F~ F/ F* FMAX FMIN FROUND FLOOR F= F< F- F+ tneg 
FROT FNIP FPICK FOVER FSWAP FALIGNED FALIGN FABS F0> F0< F0= F0<> FSIGN? F! F@ FLOATS FLOAT+ S>F 
F>D D>F FNEGATE FDROP FDUP FDEPTH FCLEAR SET-PRECISION PRECISION F2/ F2* normalize fshift >exp1 
ftemp' expx2 expx1 m1sto m1get fmove 'e2 'e1 'm3 'm2 'm1 longdiv *norm lstemp t+ t2/ t2* sign>exp 
exp>sign frshift ud2/ d2/ du< ferror &esign &sign &unsign mxdig bicl ftemp fstak fsp digits -byfp 
byfp fpmxst see seec disasm-step memstamp alu. name. disasm-cont disasm-$ insight .s dump new 
cornerstone save erase spiwe waitspi m*/ t/ t* 2r@ 2r> 2>r tnegate 2constant 2variable timer1 random 
randombit tickshh ticksh ticksl now ms endcase endof of case s" within pad unused ." mod / /mod move 
u.r .r d.r rtype u. . d. ud. (d.) #> #s # sign hold <# hld BUF BUF0 pick roll spaces */ */mod fm/mod 
sm/rem sgn constant variable m* >body create repeat while else <= >= u<= u>= ( [char] ['] eint? dint 
eint load spi> >spi spix idle xor! bic! bis! quit evaluate refill accept number \ char ' postpone 
literal abort rdrop r@ r> >r hex binary decimal unloop j i +loop loop ?do leave do recurse does> 
until again begin then if ahead ; exit :noname : ] [ immediate foldable sliteral s, compile, c, , 
allot parse parse-name source 2! 2@ cmove> cmove fill sfind align aligned words here tib init forth 
>in base state /string type count .x .x2 bl cr space c! c@ emit key key? emit? um/mod * um* d2* d0= 
m+ s>d dabs d- dnegate d+ depth io@ io! nip over dup swap u< < = invert not or and xor - + ! 2/ 2* 
cells abs bounds umax umin max min 2over 2swap +! 2dup ?dup 2drop tuck -rot rot true false drop u> 
0> 0< > 0<> <> cell+ 0= rdepth @ 1- negate 1+ arshift rshift lshift execute  ok.
  ok.
here . 11828  ok.
unused . 3532  ok.
  ok.
pi f# 1.23456e-775 f/ fs. 2.544706e775  ok.
```

My thanks to MatthiasK for his kind support with Mecrisp-Ice, to JamesB for providing the j1a cpu,
to GrantJ for shipping me the UPduino v1 and v2 boards, DaveS and CliffordW for their support with 
the IceStorm tools and to user "zapta" from the eevblog.com (tm) for his effort with Apio and Logix IDE tools.

Provided as-is.

None warranties of any kind are provided.

by IgorM, Dec 2017.
Update by IgorM, Dec 2026.

