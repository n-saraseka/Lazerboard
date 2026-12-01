import {useState} from "react";

function SubsectionItem({item, currentPage}) {
    const [collapsed, setCollapsed] = useState(true);
    const subSectionActive = item.subItems === undefined 
        ? currentPage === item.techTitle 
        : item.subItems.some(i => i.techTitle === currentPage);
    console.log(item.subItems)
    if (item.subItems !== undefined) {
        console.log(item.subItems.some(i => i.techTitle === currentPage));
    }
    
    
    return (
        <>
            {item.subItems === undefined
                ? <a href={item.url} className={`subsection-item ${subSectionActive ? 'active' : 'inactive'}`}>{item.title}</a>
                : <div className="subsection-with-subitems">
                    <div className={`subsection-item ${subSectionActive ? 'active' : 'inactive'}`}
                         onClick={() => setCollapsed(!collapsed)}>
                        {item.title}
                    </div>
                    <div className={`subsection-subitems${!collapsed ? ' uncollapsed' : ''}`}>
                        {item.subItems.map((subItem, i) => (
                            <a key={i} href={subItem.url} className={`subsection-subitem ${currentPage === subItem.techTitle ? 'active' : 'inactive'}`}>
                                {subItem.title}
                            </a>
                        ))}
                    </div>
                </div>}
        </>
    )
}

export default SubsectionItem;