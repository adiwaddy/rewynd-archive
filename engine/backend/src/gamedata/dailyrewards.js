import{perBuild as o}from"./read.js";const t=o(e=>e("dailyrewards",[])),r=()=>t().find(e=>!e.token),l=()=>t().filter(e=>e.token);export{r as defaultSchedule,l as tokenSchedules};
