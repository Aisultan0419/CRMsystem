import { useLayoutEffect } from 'react'

export default function useEmployeePageSize(listRef, footerRef, setQuery, { rowSelector = 'tbody tr', estimatedHeaderHeight = 33 } = {}) {
  useLayoutEffect(() => {
    const list = listRef.current
    const footer = footerRef.current
    const directory = list.parentElement
    const main = directory.parentElement
    let measuredWidth = 0
    let rowHeight = 0
    let timer

    function measure() {
      const width = list.getBoundingClientRect().width
      if (width !== measuredWidth) {
        measuredWidth = width
        rowHeight = 0
      }
      const rows = list.querySelectorAll(rowSelector)
      for (const row of rows) {
        rowHeight = Math.max(rowHeight, row.getBoundingClientRect().height)
      }
      const mobile = window.matchMedia('(max-width: 760px)').matches
      const headerHeight = mobile ? 0 : list.querySelector('thead')?.getBoundingClientRect().height || estimatedHeaderHeight
      const directoryStyle = getComputedStyle(directory)
      const mainStyle = getComputedStyle(main)
      const footerStyle = getComputedStyle(footer)
      const available = window.innerHeight - (list.getBoundingClientRect().top + window.scrollY)
        - headerHeight - footer.getBoundingClientRect().height
        - parseFloat(footerStyle.marginTop) - parseFloat(footerStyle.marginBottom)
        - parseFloat(directoryStyle.paddingBottom) - parseFloat(mainStyle.paddingBottom) - 2
      const pageSize = Math.max(1, Math.min(30, Math.floor(available / (rowHeight || (mobile ? 200 : 51)))))
      setQuery(previous => {
        if (previous.pageSize === pageSize) return previous
        const firstItem = (previous.page - 1) * previous.pageSize
        return { ...previous, pageSize, page: Math.floor(firstItem / pageSize) + 1 }
      })
    }

    function scheduleMeasure() {
      clearTimeout(timer)
      timer = setTimeout(measure, 100)
    }

    measure()
    const observer = new ResizeObserver(scheduleMeasure)
    observer.observe(main)
    observer.observe(list)
    observer.observe(footer)
    window.addEventListener('resize', scheduleMeasure)
    return () => {
      clearTimeout(timer)
      observer.disconnect()
      window.removeEventListener('resize', scheduleMeasure)
    }
  }, [listRef, footerRef, setQuery, rowSelector, estimatedHeaderHeight])
}
