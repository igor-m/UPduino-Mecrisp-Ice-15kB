
`default_nettype none

// Mecrisp-Ice Forth port for Spartan6 SLX9 board by IgorM FEB-2026
// For more info see the Mecrisp-Ice repo https://sourceforge.net/projects/mecrisp/files/
// works under ISE 14.7
// This is the main.v under Logix IDE (perhaps rename the top to main below)

 // ######   ADDRESSING DEFINES for IOs and PERIPHERALs   #################

        `define addr_porta_in        16'd01  // 
        `define addr_porta_out       16'd02  // 
        `define addr_porta_dir       16'd03  // 
        
        `define addr_portb_in        16'd11  // 
        `define addr_portb_out       16'd12  // 
        `define addr_portb_dir       16'd13  //      
        
        `define addr_int_flgs        16'd40   // 
        `define addr_int_mask        16'd41   //    
        
        `define addr_tickssl         16'd100  // 
        `define addr_tickssh         16'd101  // 
        `define addr_ticksample      16'd102  // "now"
        
        `define addr_timer1c         16'd200  // for 16bit timer1
   
        // these must stay on following addresses (hardcoded in forth words perhaps)
        `define addr_misc3           16'h0008 //
        `define addr_uart0           16'h1000 // 
        `define addr_misc13          16'h2000 //  
        
        //`define addr_ticks           16'h4000  //         
        `define addr_cycles          16'h8000  //  
      

module top(

           input wire clk50,        // 50MHz external clock

           output wire [7:0]  GPIO_LED,  // board LEDS

           output wire TXD,        // UART TX
           input  wire RXD,        // UART RX

           output wire CTS,        // UART CTS - PIO3_05
           input  wire RTS,        // UART RTS - PIO3_06

           output wire BSF_SCK,     // SPI Flash SCK
           input  wire BSF_MISO,    // SPI Flash MISO
           output wire BSF_MOSI,    // SPI Flash MOSI
           output wire BSF_CS,      // SPI Flash CS
           
           input wire INTR0,
           input wire INTR1,
           input wire INTR2,
           input wire INTR3,

           output wire PIO1_18,    // IR TXD
           input  wire PIO1_19,    // IR RXD
           output wire PIO1_20,    // IR SD

           inout wire [15:0] PORTA,
           inout wire [15:0] PORTB,
           //inout wire [15:0] PORTC,
           
           input wire reset_button
);

  // ######   50MHz external Clock   #########################################

  wire clk = clk50;

  // ######   Reset logic   ###################################

  reg [5:0] reset_cnt = 0;
  wire resetq = &reset_cnt;   // log0 = reset button released

  always @(posedge clk) begin
      if (reset_button)       // button pressed -> hold in reset
          reset_cnt <= 0;     
      else                     // button released -> count up to release reset
          reset_cnt <= reset_cnt + !resetq;
  end

  // ######   Bus    ##########################################

  wire io_rd, io_wr;
  wire [15:0] io_addr;
  wire [15:0] io_dout;
  wire [15:0] io_din;
  
  reg [7:0] interrupt = 0;       // up to 8 Interrupts pending, the bit 7 is the highest priority interrupt
  reg [7:0] int_mask  = 0;       // intr enable mask - 1 means the x-th interrupt is enabled
  reg [7:0] int_flags = 0;       // flags for clearing the processed interrupts (off the ISRs)

  // ######   PROCESSOR   #####################################

  j1 _j1(
    .clk(clk),
    .resetq(resetq),

    .io_rd(io_rd),
    .io_wr(io_wr),
    
    .io_dout(io_dout),
    .io_din(io_din),
    .io_addr(io_addr),

    .int_rqst( interrupt & int_mask )
  );

  // ######   INT_0  Falling EDGE  ################################
  
  reg [2:0] int0dly;
  wire int0e;
  
  // INT0 input synchronizer and edge detector
  
    always @(posedge clk) 
        int0dly <= {int0dly[1:0], INTR0};
 
    //assign int0e = (int0dly[2:1] == 2'b01);     // rising edge detector
    assign int0e = (int0dly[2:1] == 2'b10);  // falling edge detector

    always @(posedge clk)
    if (int0e == 1)
        interrupt[0] <= 1;
    else
        interrupt[0] <= interrupt[0] & int_flags[0];
        
  // ######   INT_1  Falling EDGE  ################################
  
  reg [2:0] int1dly;
  wire int1e;
  
  // INT1 input synchronizer and edge detector
  
    always @(posedge clk) 
        int1dly <= {int1dly[1:0], INTR1};
 
    //assign int1e = (int1dly[2:1] == 2'b01);     // rising edge detector
    assign int1e = (int1dly[2:1] == 2'b10);  // falling edge detector
    
    always @(posedge clk)
    if (int1e == 1)
        interrupt[1] <= 1;
    else
        interrupt[1] <= interrupt[1] & int_flags[1];

  // ######   INT_2 Falling EDGE  ################################
  
  reg [2:0] int2dly;
  wire int2e;
  
  // INT2 input synchronizer and edge detector
  
    always @(posedge clk) 
        int2dly <= {int2dly[1:0], INTR2};
 
    //assign int2e = (int2dly[2:1] == 2'b01);     // rising edge detector
    assign int2e = (int2dly[2:1] == 2'b10);  // falling edge detector
 
    always @(posedge clk)
    if (int2e == 1)
        interrupt[2] <= 1;
    else
        interrupt[2] <= interrupt[2] & int_flags[2];

  // ######   INT_3  Falling SEDGE  ################################
  
  reg [2:0] int3dly;
  wire int3e;
  
  // INT3 input synchronizer and edge detector
  
    always @(posedge clk) 
        int3dly <= {int3dly[1:0], INTR3};
 
    //assign int3e = (int3dly[2:1] == 2'b01);     // rising edge detector
    assign int3e = (int3dly[2:1] == 2'b10);  // falling edge detector
 
    always @(posedge clk)
    if (int3e == 1)
        interrupt[3] <= 1;
    else
        interrupt[3] <= interrupt[3] & int_flags[3];


        // ######   32 bit CPU TICKS   ##################################
      
        reg  [31:0] ticks = 0;
        reg  [31:0] tickss = 0;
      
        // CPU timer ticks increment
      
        always @(posedge clk)
           ticks <= ticks + 1;
      
        // sample the ticks with "now"
      
        always @(posedge clk)
           if (io_wr & (io_addr == `addr_ticksample))  tickss[31:0] <= ticks;
      
      
        // ###########  Periodic Timer1 (millis) INTERRUPT 7  ########
      
        reg [15:0] timer1 = 0;
        reg [15:0] timer1c = 0;
      
        wire [15:0] timer1_minus_1 = timer1 - 1;
      
        always @(posedge clk)
          if ( (io_wr & (io_addr == `addr_timer1c)) || ( interrupt[7] == 1 ) )
              timer1[15:0] <= timer1c[15:0];
          else
              timer1 <= timer1_minus_1;
      
        always @(posedge clk)                               // Generate interrupt INT_7 on timer1 compare
          if (timer1 == 1) 
              interrupt[7] <= 1;                            // Set the interrupt INT_7
          else
                                                            // Example of clearing the interrupt pending flag:
              interrupt[7] <= interrupt[7] & int_flags[7];  // Clear the pending interrupt (off the ISR)
              
  
  // ######   CYCLES   ########################################

  reg [15:0] cycles;

  always @(posedge clk) cycles <= cycles + 1;

  // ######   PORTA   ###########################################

  reg  [15:0] porta_dir;   // 1:output, 0:input
  reg  [15:0] porta_out;
  wire [15:0] porta_in;
  
    // Drive or float pins
  assign PORTA = porta_dir ? porta_out : 16'bz;
  assign porta_in = PORTA;


  // ######   PORTB   ###########################################

  reg  [15:0] portb_dir;   // 1:output, 0:input
  reg  [15:0] portb_out;
  wire [15:0] portb_in;

  assign PORTB = portb_dir ? portb_out : 16'bz;
  assign portb_in = PORTB;

/*
  // ######   PORTC   ###########################################

  reg  [15:0] portc_dir;   // 1:output, 0:input
  reg  [15:0] portc_out;
  wire [15:0] portc_in;

  assign PORTC = portc_dir ? portc_out : 16'bz;
  assign portc_in = PORTC;
*/

  // ######   UART   ##########################################
  // an RxD 3FF input synchroniser
  reg [2:0] rxddly;
  always @(posedge clk)
    rxddly <= {rxddly[1:0], RXD};
    
  wire uart0_valid, uart0_busy;
  wire [7:0] uart0_data;
  wire uart0_wr = io_wr & (io_addr == `addr_uart0);
  wire uart0_rd = io_rd & (io_addr == `addr_uart0);

  buart _uart0 (
     .clk(clk),
     .resetq(resetq),
     .rx(rxddly[2]),
     .tx(TXD),
     .rd(uart0_rd),
     .wr(uart0_wr),
     .valid(uart0_valid),
     .busy(uart0_busy),
     .tx_data(io_dout[7:0]),
     .rx_data(uart0_data));

  // ######   LEDS & PIOS   ###################################

  reg [5:0] PIOS;
  assign {CTS, PIO1_20, PIO1_18, BSF_SCK, BSF_MOSI, BSF_CS} = PIOS;
  reg [7:0] LEDS;
  
  assign GPIO_LED = LEDS;

  // ######   RING OSCILLATOR   ###############################

  // Ring oscillator (prevent optimization!)  (* KEEP = "TRUE" *)
  (* KEEP = "TRUE" *)
  (* S = "TRUE" *)
  (* syn_keep = "TRUE" *)
  wire [6:0] ro;
  
  (* KEEP = "TRUE" *)
  (* S = "TRUE" *)
  wire random;
  
  // LUT1 inverter chain
  LUT1 #(.INIT(2'b01)) l0 (.I0(ro[6]), .O(ro[0]));
  LUT1 #(.INIT(2'b01)) l1 (.I0(ro[0]), .O(ro[1]));
  LUT1 #(.INIT(2'b01)) l2 (.I0(ro[1]), .O(ro[2]));
  LUT1 #(.INIT(2'b01)) l3 (.I0(ro[2]), .O(ro[3]));
  LUT1 #(.INIT(2'b01)) l4 (.I0(ro[3]), .O(ro[4]));
  LUT1 #(.INIT(2'b01)) l5 (.I0(ro[4]), .O(ro[5]));
  LUT1 #(.INIT(2'b01)) l6 (.I0(ro[5]), .O(ro[6]));
  
  reg anchor /* synthesis syn_keep=1 keep=1 */;
  
  always @(posedge clk)
      anchor <= ro[0];
  
  assign random = anchor;
 

  // ############### IOs #####################
  
  assign io_din =
  
    ((io_addr == `addr_int_flgs)       ?      int_flags            : 16'd0) |
    ((io_addr == `addr_int_mask)       ?      int_mask             : 16'd0) |
    
    ((io_addr == `addr_tickssl)        ?      tickss[15:0]         : 16'd0) |
    ((io_addr == `addr_tickssh)        ?      tickss[31:16]        : 16'd0) |

    ((io_addr == `addr_porta_in)  ?         porta_in                                                 : 16'd0) |
    ((io_addr == `addr_porta_out) ?         porta_out                                                : 16'd0) |
    ((io_addr == `addr_porta_dir) ?         porta_dir                                                : 16'd0) |
    ((io_addr == `addr_misc3)     ? { 2'd0, LEDS, PIOS}                                              : 16'd0) |


    ((io_addr == `addr_portb_in)  ?         portb_in                                                 : 16'd0) |
    ((io_addr == `addr_portb_out) ?         portb_out                                                : 16'd0) |
    ((io_addr == `addr_portb_dir) ?         portb_dir                                                : 16'd0) |

    ((io_addr == `addr_uart0)     ? { 8'd0, uart0_data}                                              : 16'd0) |
    ((io_addr == `addr_misc13)    ? {10'd0, random, RTS, PIO1_19, BSF_MISO, uart0_valid, !uart0_busy} : 16'd0) |
    //((io_addr == `addr_ticks)     ?         ticks                                                    : 16'd0) |
    ((io_addr == `addr_cycles)    ?         cycles                                                   : 16'd0) ;

  always @(posedge clk) begin
  
    if (io_wr & (io_addr == `addr_int_flgs))  int_flags <= io_dout[7:0];
    if (io_wr & (io_addr == `addr_int_mask))  int_mask  <= io_dout[7:0];
    
    if (io_wr & (io_addr == `addr_timer1c))    timer1c[15:0] <= io_dout;
 
    if (io_wr & (io_addr == `addr_porta_out))  porta_out <= io_dout;
    if (io_wr & (io_addr == `addr_porta_dir))  porta_dir <= io_dout;
 
    if (io_wr & (io_addr == `addr_portb_out))  portb_out <= io_dout;
    if (io_wr & (io_addr == `addr_portb_dir))  portb_dir <= io_dout;
    
    if (io_wr & (io_addr == `addr_misc3))     {LEDS, PIOS} <= io_dout[13:0];

  end

endmodule // top
