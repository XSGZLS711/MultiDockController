// 用法：osascript -l JavaScript click.js <x> <y> [left|right|move]   坐标是屏幕点（1470 宽）
ObjC.import('CoreGraphics');
function run(argv){
  const x=parseFloat(argv[0]), y=parseFloat(argv[1]), kind=argv[2]||'left';
  const p=$.CGPointMake(x,y);
  const mv=$.CGEventCreateMouseEvent(null,$.kCGEventMouseMoved,p,0);
  $.CGEventPost($.kCGHIDEventTap,mv); delay(0.15);
  if(kind==='move') return 'moved';
  const down= kind==='right'?$.kCGEventRightMouseDown:$.kCGEventLeftMouseDown;
  const up= kind==='right'?$.kCGEventRightMouseUp:$.kCGEventLeftMouseUp;
  const btn= kind==='right'?1:0;
  const d=$.CGEventCreateMouseEvent(null,down,p,btn); $.CGEventPost($.kCGHIDEventTap,d); delay(0.08);
  const u=$.CGEventCreateMouseEvent(null,up,p,btn); $.CGEventPost($.kCGHIDEventTap,u);
  return 'clicked '+kind+' '+x+','+y;
}
