// Set by the "Touch ..." graphs, one plain number each: the app's graphs pass numbers on safely.
#define TOUCH_GLOBAL(n) float n##X, n##Y, n##Z, n##U;
#define TOUCH_OF(n) float4(n##X, n##Y, n##Z, n##U)
TOUCH_GLOBAL(_QWMe) TOUCH_GLOBAL(_QWHand0) TOUCH_GLOBAL(_QWHand1)
TOUCH_GLOBAL(_QWTool0) TOUCH_GLOBAL(_QWTool1) TOUCH_GLOBAL(_QWTool2) TOUCH_GLOBAL(_QWTool3) TOUCH_GLOBAL(_QWTool4)
TOUCH_GLOBAL(_QWOther0) TOUCH_GLOBAL(_QWOther1) TOUCH_GLOBAL(_QWOther2) TOUCH_GLOBAL(_QWOther3)
TOUCH_GLOBAL(_QWOther4) TOUCH_GLOBAL(_QWOther5) TOUCH_GLOBAL(_QWOther6) TOUCH_GLOBAL(_QWOther7)
float _QWTool0F; // height of the shovel's forward: which face of the blade is up
