const b={cellsX:3,cellsY:2,offsetX:0,offsetY:0,offsetZ:0,hasRoundedCorners:true,hasMagnets:false,magnetDiameter:6,magnetClearance:.1,magnetDepth:3,hasFiller:false,hasSolidFiller:true,fillerLeft:0,fillerRight:0,fillerFront:0,fillerBack:0,hasSplit:false,bedX:250,bedY:250};
module.exports=Object.entries({
 hero:{cellsX:4,cellsY:3}, mag:{cellsX:2,cellsY:2,hasMagnets:true}, plain:{cellsX:2,cellsY:2},
 fill:{cellsX:2,cellsY:2,hasFiller:true,fillerLeft:20,fillerBack:20},
 pocket:{cellsX:2,cellsY:2,hasFiller:true,fillerLeft:20,fillerBack:20,hasSolidFiller:false},
 drawer:{cellsX:9,cellsY:7,hasFiller:true,fillerLeft:10.5,fillerRight:10.5,fillerFront:2.5,fillerBack:2.5,hasSplit:true},
}).map(([n,o])=>[n,{...b,...o}]);
