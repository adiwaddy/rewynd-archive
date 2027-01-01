import{setBanner as a}from"../../../profiles/banner.js";function t({req:o,session:e}){const{homebaseBannerIconId:n,homebaseBannerColorId:r}=o.body??{};a(e,n,r)}export{t as setHomebaseBanner};
