import{castVote as e}from"../../../store/communityvotes.js";function n({req:t,session:o,profileId:r}){r==="athena"&&e(o,String(t.body?.offerId??""))}export{n as applyVote};
