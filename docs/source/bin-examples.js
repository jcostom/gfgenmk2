const b={style:"CLASSIC",cellsX:1,cellsY:1,heightUnits:3,wallThickness:1.2,dividerThickness:.8,insideFillet:.6,offsetX:0,offsetY:0,offsetZ:0,hasLip:true,hasScoop:false,hasLabel:false,labelDepth:6,labelDrop:0,hasMagnets:false,magnetDiameter:6,magnetClearance:.1,magnetDepth:3,hasScrews:false,screwSize:"M3",screwDiameter:3,screwDepth:4.75,divideX:false,countX:2,sizesX:[],divideY:false,countY:2,sizesY:[],labelEveryRow:false,scoopEveryRow:false};
module.exports=Object.entries({
 plain:{}, light:{style:"LIGHT"}, solid:{style:"SOLID"},
 hero:{cellsX:2,cellsY:2,heightUnits:3.5,hasLabel:true,labelDepth:10,hasScoop:true,divideX:true,countX:3},
 hero2:{heightUnits:2},hero3:{cellsY:2,heightUnits:5,divideY:true},
 scoop:{cellsX:2,heightUnits:4,hasScoop:true,hasLabel:true,labelDepth:10},
 comp:{cellsX:3,cellsY:2,divideX:true,countX:3,sizesX:[{sizingX:"FIXED",lengthX:30},{sizingX:"PERCENT_OF_REST",percentX:70}],divideY:true,countY:2},
 under:{cellsX:2,hasMagnets:true,hasScrews:true},
}).map(([n,o])=>[n,{...b,...o}]);
