import {useState} from "react";
import SubsectionItem from "./SubsectionItem.jsx";
function HeaderItemWithSubsection({sectionTitle, currentPage, subItems}) {
    const [collapsed, setCollapsed] = useState(true);
    
    return (<div className="item-with-subsection">
        <span className="subsection-header" onClick={() => setCollapsed(!collapsed)}>{sectionTitle}</span>
        <div className={`subsection${!collapsed ? ' uncollapsed' : ''}`}>
            {subItems.map((item, i) => (<SubsectionItem key={i} item={item} currentPage={currentPage}/>))}
        </div>
    </div>)
}
export default HeaderItemWithSubsection;